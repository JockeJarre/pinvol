using System;
using System.Collections.Generic;
using System.Linq;

namespace PinVol.Core
{
    // How the sound card turns the Windows volume scalar (0..1) into dB. Each card has its own curve, so
    // PinVol notes the dB the card reports (IAudioEndpointVolume.GetMasterVolumeLevel) every time it sets a
    // level, and interpolates between those points. Until there are two points, 20·log10(scalar) is used.
    public sealed class VolumeCurve
    {
        public const int MaxPoints = 200;

        // scalar in thousandths -> dB
        readonly SortedDictionary<int, float> points = new SortedDictionary<int, float>();

        public int Count { get { return points.Count; } }

        public IEnumerable<KeyValuePair<float, float>> Points
        {
            get { return points.Select(p => new KeyValuePair<float, float>(p.Key / 1000f, p.Value)); }
        }

        // Note a point. Returns true if it is new or changed.
        public bool Add(float scalar, float dB)
        {
            if (float.IsNaN(dB) || float.IsInfinity(dB) || scalar <= 0 || scalar > 1.0001f)
                return false;
            int k = (int)Math.Round(scalar * 1000);
            if (k < 1) return false;
            float old;
            if (points.TryGetValue(k, out old) && Math.Abs(old - dB) < 0.01f)
                return false;
            points[k] = dB;
            while (points.Count > MaxPoints)
            {
                // drop the point closest to its neighbour (keeps the spread)
                var keys = points.Keys.ToList();
                int drop = keys[1];
                int best = int.MaxValue;
                for (int i = 1; i < keys.Count - 1; ++i)
                {
                    int gap = keys[i + 1] - keys[i - 1];
                    if (gap < best) { best = gap; drop = keys[i]; }
                }
                points.Remove(drop);
            }
            return true;
        }

        static double Log(double s) { return 20.0 * Math.Log10(Math.Max(s, 1e-4)); }

        // dB at a scalar. Between points: straight line on log(scalar); outside them, the nearest two
        // points' slope (or plain 20·log10 with fewer than two points).
        public double DbAt(float scalar)
        {
            double s = Math.Max(0.001, Math.Min(1.0, scalar));
            if (points.Count == 0)
                return Log(s);
            var pts = points.Select(p => new KeyValuePair<double, double>(Log(p.Key / 1000.0), p.Value)).ToList();
            double x = Log(s);
            if (pts.Count == 1)
                return pts[0].Value + (x - pts[0].Key);

            int i;
            if (x <= pts[0].Key) i = 0;
            else if (x >= pts[pts.Count - 1].Key) i = pts.Count - 2;
            else
            {
                i = 0;
                while (i < pts.Count - 2 && x > pts[i + 1].Key) ++i;
            }
            double x0 = pts[i].Key, y0 = pts[i].Value, x1 = pts[i + 1].Key, y1 = pts[i + 1].Value;
            if (Math.Abs(x1 - x0) < 1e-9)
                return y0;
            return y0 + (y1 - y0) * (x - x0) / (x1 - x0);
        }

        // The scalar that gives this dB (bisection; the curve rises with the scalar). Clamped to 0.01..1.
        public float ScalarFor(double dB)
        {
            double lo = 0.01, hi = 1.0;
            if (DbAt((float)lo) >= dB) return (float)lo;
            if (DbAt((float)hi) <= dB) return (float)hi;
            for (int n = 0; n < 40; ++n)
            {
                double mid = (lo + hi) / 2;
                if (DbAt((float)mid) < dB) lo = mid; else hi = mid;
            }
            return (float)((lo + hi) / 2);
        }
    }

    // The level for a new table from measured loudness.
    //
    // "Native" loudness N = what the table sounds like before PinVol's level (LUFS of the loopback capture,
    // less the card's dB if the capture is taken after the Windows volume). For a table whose level you set
    // by ear, N + dB(day global × your level × the card's relative level) is how loud you want a table to
    // be. The target is the median of that over those tables; a new table gets the level that lands on it.
    public static class LevelTarget
    {
        public const int DefaultMinTables = 5;

        public sealed class Sample
        {
            public string Key;
            public double Native;       // LUFS
            public float Level;         // the table level you chose (fraction)
        }

        // perceived loudness of a sample at the day global level
        public static double Perceived(Sample s, float globalDay, float relLevel, VolumeCurve curve)
        {
            return s.Native + curve.DbAt(globalDay * s.Level * relLevel);
        }

        public static double Median(IList<double> values)
        {
            var v = values.OrderBy(x => x).ToList();
            int n = v.Count;
            if (n == 0) return double.NaN;
            return n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2.0;
        }

        // The target loudness, or null with fewer than minTables samples
        public static double? Target(IEnumerable<Sample> samples, float globalDay, float relLevel, VolumeCurve curve, int minTables = DefaultMinTables)
        {
            var p = samples.Select(s => Perceived(s, globalDay, relLevel, curve)).Where(x => !double.IsNaN(x) && !double.IsInfinity(x)).ToList();
            if (p.Count < Math.Max(1, minTables))
                return null;
            return Median(p);
        }

        // The table level (fraction, whole percent, 0.01..1) that brings a table of this native loudness
        // to the target
        public static float LevelFor(double native, double target, float globalDay, float relLevel, VolumeCurve curve)
        {
            float scalar = curve.ScalarFor(target - native);
            double denom = Math.Max(1e-4, (double)globalDay * relLevel);
            double level = scalar / denom;
            level = Math.Round(level * 100.0) / 100.0;
            return (float)Math.Max(0.01, Math.Min(1.0, level));
        }

        // Native loudness from a capture: 'captured' LUFS; 'deviceDb' the card's dB during the capture;
        // 'afterVolume' whether this card's loopback is taken after the Windows volume.
        public static double Native(double captured, double deviceDb, bool afterVolume)
        {
            return afterVolume ? captured - deviceDb : captured;
        }
    }
}
