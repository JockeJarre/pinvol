using System;
using System.Collections.Generic;
using System.Linq;

namespace PinVol.Core
{
    // A ramp of one sound card's volume (Windows volume scalar, 0..1) from one level to another
    public sealed class Fade
    {
        public float From { get; private set; }
        public float To { get; private set; }
        public DateTime Start { get; private set; }
        public int DurationMs { get; private set; }

        public Fade(float from, float to, DateTime start, int durationMs)
        {
            From = from; To = to; Start = start; DurationMs = Math.Max(0, durationMs);
        }

        public float ValueAt(DateTime now)
        {
            if (DurationMs <= 0)
                return To;
            double t = (now - Start).TotalMilliseconds / DurationMs;
            if (t <= 0) return From;
            if (t >= 1) return To;
            return (float)(From + (To - From) * t);
        }

        public bool DoneAt(DateTime now)
        {
            return DurationMs <= 0 || (now - Start).TotalMilliseconds >= DurationMs;
        }
    }

    // The fades in progress, one per sound card. The Windows volume scalar is already a listening curve,
    // so a straight line on it sounds even.
    public sealed class FadeSet
    {
        readonly Dictionary<string, Fade> fades = new Dictionary<string, Fade>(StringComparer.Ordinal);

        public bool Active { get { return fades.Count != 0; } }

        // Start a fade to 'to'. A fade already running for this card starts the new one from where it is.
        public void Start(string id, float current, float to, DateTime now, int durationMs)
        {
            float from = current;
            Fade f;
            if (fades.TryGetValue(id, out f))
                from = f.ValueAt(now);
            if (durationMs <= 0 || Math.Abs(to - from) < 0.0005f)
            {
                fades.Remove(id);
                return;
            }
            fades[id] = new Fade(from, to, now, durationMs);
        }

        public bool TryValue(string id, DateTime now, out float value)
        {
            Fade f;
            if (fades.TryGetValue(id, out f))
            {
                value = f.ValueAt(now);
                return true;
            }
            value = 0;
            return false;
        }

        public bool IsFading(string id) { return fades.ContainsKey(id); }

        public void Cancel(string id) { fades.Remove(id); }

        public void Clear() { fades.Clear(); }

        // One step: the level for each card now; finished fades are removed after their last step.
        public List<KeyValuePair<string, float>> Step(DateTime now)
        {
            var result = fades.Select(p => new KeyValuePair<string, float>(p.Key, p.Value.ValueAt(now))).ToList();
            foreach (var id in fades.Where(p => p.Value.DoneAt(now)).Select(p => p.Key).ToList())
                fades.Remove(id);
            return result;
        }
    }
}
