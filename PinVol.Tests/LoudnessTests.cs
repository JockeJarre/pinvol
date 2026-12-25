using System;
using System.Collections.Generic;
using System.Linq;
using PinVol.Core;
using Xunit;

namespace PinVol.Tests
{
    public class LoudnessTests
    {
        const int Fs = 48000;

        // interleaved sine, amplitude in dBFS (peak), the same on every channel listed in 'on'
        static float[] Sine(double seconds, double freq, double dbfs, int channels, int[] on = null, int fs = Fs)
        {
            int n = (int)(seconds * fs);
            double a = Math.Pow(10, dbfs / 20);
            var buf = new float[n * channels];
            for (int i = 0; i < n; ++i)
            {
                float v = (float)(a * Math.Sin(2 * Math.PI * freq * i / fs));
                for (int c = 0; c < channels; ++c)
                    if (on == null || on.Contains(c))
                        buf[i * channels + c] = v;
            }
            return buf;
        }

        static double Measure(float[] buf, int channels, int fs = Fs)
        {
            var m = new LoudnessMeter(fs, channels);
            m.Add(buf, buf.Length / channels);
            return m.Integrated();
        }

        [Fact]
        public void Coefficients48k()
        {
            // the values printed in ITU-R BS.1770-4
            var s = LoudnessMeter.ShelfCoefficients(48000);
            Assert.Equal(1.53512485958697, s[0], 6);
            Assert.Equal(-2.69169618940638, s[1], 6);
            Assert.Equal(1.19839281085285, s[2], 6);
            Assert.Equal(-1.69065929318241, s[3], 6);
            Assert.Equal(0.73248077421585, s[4], 6);
            var h = LoudnessMeter.HighPassCoefficients(48000);
            Assert.Equal(1.0, h[0], 6);
            Assert.Equal(-2.0, h[1], 6);
            Assert.Equal(1.0, h[2], 6);
            Assert.Equal(-1.99004745483398, h[3], 6);
            Assert.Equal(0.99007225036621, h[4], 6);
        }

        [Fact]
        public void EbuReferenceStereoSine()
        {
            // EBU Tech 3341 case 1: 1 kHz sine at -23 dBFS on both channels = -23.0 LUFS
            Assert.Equal(-23.0, Measure(Sine(20, 1000, -23, 2), 2), 1);
        }

        [Fact]
        public void EbuReferenceMinus33()
        {
            Assert.Equal(-33.0, Measure(Sine(20, 1000, -33, 2), 2), 1);
        }

        [Fact]
        public void OtherRates()
        {
            Assert.Equal(-23.0, Measure(Sine(10, 1000, -23, 2, null, 44100), 2, 44100), 1);
            Assert.Equal(-23.0, Measure(Sine(10, 1000, -23, 2, null, 96000), 2, 96000), 1);
        }

        [Fact]
        public void OneChannelIsThreeDbLess()
        {
            Assert.Equal(-26.0, Measure(Sine(10, 1000, -23, 2, new[] { 0 }), 2), 1);
        }

        [Fact]
        public void SurroundWeight()
        {
            // 7.1: a sine only on a side channel counts 1.41 (≈ +1.5 dB) against a front channel
            double front = Measure(Sine(10, 1000, -23, 8, new[] { 0 }), 8);
            double side = Measure(Sine(10, 1000, -23, 8, new[] { 6 }), 8);
            Assert.Equal(10 * Math.Log10(1.41), side - front, 2);
            // LFE isn't counted
            Assert.True(double.IsNegativeInfinity(Measure(Sine(10, 60, -10, 8, new[] { 3 }), 8)));
        }

        [Fact]
        public void SilenceIsGatedOut()
        {
            var tone = Sine(10, 1000, -20, 2);
            var both = tone.Concat(new float[tone.Length]).ToArray();
            // the few 400 ms blocks across the edge count a little quieter, as BS.1770 says
            Assert.InRange(Measure(both, 2), -20.15, -19.95);
        }

        [Fact]
        public void QuietPartBelowRelativeGate()
        {
            // -20 and -40 LUFS halves: the relative gate (about -33) drops the quiet half
            var loud = Sine(10, 1000, -20, 2);
            var quiet = Sine(10, 1000, -40, 2);
            Assert.InRange(Measure(loud.Concat(quiet).ToArray(), 2), -20.15, -19.95);
        }

        [Fact]
        public void QuietPartAboveRelativeGateCounts()
        {
            // -20 and -26: both above the gate; the energy mean is about -22.0
            var loud = Sine(10, 1000, -20, 2);
            var quiet = Sine(10, 1000, -26, 2);
            double expected = -0.691 + 10 * Math.Log10((Math.Pow(10, (-20 + 0.691) / 10) + Math.Pow(10, (-26 + 0.691) / 10)) / 2);
            Assert.Equal(expected, Measure(loud.Concat(quiet).ToArray(), 2), 1);
        }

        [Fact]
        public void PinkishNoiseKnownLevel()
        {
            // white noise at a known RMS on two channels; K-weighting lifts highs, so allow a range
            var rnd = new Random(1);
            int n = Fs * 10;
            var buf = new float[n * 2];
            for (int i = 0; i < buf.Length; ++i)
                buf[i] = (float)((rnd.NextDouble() * 2 - 1) * 0.1);
            double l = Measure(buf, 2);
            // RMS 0.1/sqrt(3) per channel = -24.8 dBFS; two channels +3 dB, K-weighting a couple of dB up
            Assert.InRange(l, -23.0, -18.0);
        }

        [Fact]
        public void AllSilent()
        {
            Assert.True(double.IsNegativeInfinity(Measure(new float[Fs * 2 * 5], 2)));
        }

        [Fact]
        public void ChunkedFeedSameResult()
        {
            var buf = Sine(10, 440, -18, 2);
            var m = new LoudnessMeter(Fs, 2);
            int frames = buf.Length / 2, pos = 0, chunk = 441;
            while (pos < frames)
            {
                int k = Math.Min(chunk, frames - pos);
                m.Add(buf, pos * 2, k);
                pos += k;
            }
            Assert.Equal(Measure(buf, 2), m.Integrated(), 6);
            int gated;
            m.Integrated(out gated);
            Assert.InRange(gated, 90, 100);
        }
    }

    public class LevelTargetTests
    {
        static VolumeCurve Log20()
        {
            // a card whose dB is 20·log10(scalar) exactly
            var c = new VolumeCurve();
            foreach (var s in new[] { 0.05f, 0.1f, 0.2f, 0.4f, 0.8f, 1.0f })
                c.Add(s, (float)(20 * Math.Log10(s)));
            return c;
        }

        [Fact]
        public void CurveInterpolatesAndInverts()
        {
            var c = new VolumeCurve();
            c.Add(0.1f, -40f);
            c.Add(1.0f, 0f);
            Assert.Equal(-20.0, c.DbAt((float)Math.Sqrt(0.1)), 2);   // halfway on log(scalar)
            Assert.Equal(0.3162f, c.ScalarFor(-20.0), 3);
            Assert.Equal(1.0f, c.ScalarFor(5.0), 3);
            Assert.Equal(0.01f, c.ScalarFor(-200.0), 3);
        }

        [Fact]
        public void CurveWithoutPoints()
        {
            var c = new VolumeCurve();
            Assert.Equal(-6.02, c.DbAt(0.5f), 2);
            c.Add(0.5f, -10f);
            Assert.Equal(-10.0, c.DbAt(0.5f), 2);
            Assert.Equal(-10.0 + 6.02, c.DbAt(1.0f), 2);
        }

        [Fact]
        public void CurveKeepsAtMostMaxPoints()
        {
            var c = new VolumeCurve();
            for (int i = 1; i <= 1000; ++i)
                c.Add(i / 1000f, (float)(20 * Math.Log10(i / 1000.0)));
            Assert.Equal(VolumeCurve.MaxPoints, c.Count);
            Assert.Equal(-6.02, c.DbAt(0.5f), 1);
        }

        [Fact]
        public void Median()
        {
            Assert.Equal(2, LevelTarget.Median(new List<double> { 3, 1, 2 }));
            Assert.Equal(2.5, LevelTarget.Median(new List<double> { 4, 1, 2, 3 }));
        }

        [Fact]
        public void NeedsFiveTables()
        {
            var c = Log20();
            var four = Enumerable.Range(0, 4).Select(i => new LevelTarget.Sample { Key = "VP." + i, Native = -15, Level = 0.2f }).ToList();
            Assert.Null(LevelTarget.Target(four, 1.0f, 1.0f, c));
            four.Add(new LevelTarget.Sample { Key = "VP.5", Native = -15, Level = 0.2f });
            Assert.NotNull(LevelTarget.Target(four, 1.0f, 1.0f, c));
        }

        [Fact]
        public void NewTableLandsOnTheMedian()
        {
            var c = Log20();
            // five tables set by ear: each one, at its level, comes out at -29 "perceived" except one outlier
            var samples = new List<LevelTarget.Sample>
            {
                new LevelTarget.Sample { Native = -15.0, Level = 0.2f },     // -15 + 20log(0.2)=-13.98 -> -28.98
                new LevelTarget.Sample { Native = -11.0, Level = 0.126f },   // -11 - 17.99 = -28.99
                new LevelTarget.Sample { Native = -19.0, Level = 0.316f },   // -19 - 10.0 = -29.0
                new LevelTarget.Sample { Native = -9.0, Level = 0.1f },      // -9 - 20 = -29
                new LevelTarget.Sample { Native = -20.0, Level = 1.0f },     // outlier: -20
            };
            double t = LevelTarget.Target(samples, 1.0f, 1.0f, c).Value;
            Assert.Equal(-29.0, t, 1);
            // a loud new table (native -13) needs -16 dB: scalar 0.158
            Assert.Equal(0.16f, LevelTarget.LevelFor(-13.0, t, 1.0f, 1.0f, c), 3);
        }

        [Fact]
        public void GlobalAndRelativeLevelDivideOut()
        {
            var c = Log20();
            // same as above, but the day global is 50 %: the table level must be twice as high
            float lv = LevelTarget.LevelFor(-13.0, -29.0, 0.5f, 1.0f, c);
            Assert.Equal(0.32f, lv, 3);
            Assert.Equal(1.0f, LevelTarget.LevelFor(-40.0, -10.0, 0.5f, 1.0f, c), 3);   // clamped
        }

        [Fact]
        public void NativeFromCapture()
        {
            Assert.Equal(-20.0, LevelTarget.Native(-20.0, -12.0, false));
            Assert.Equal(-8.0, LevelTarget.Native(-20.0, -12.0, true));
        }
    }
}
