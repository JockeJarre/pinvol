using System;
using System.Collections.Generic;
using System.Linq;

namespace PinVol.Core
{
    // Loudness per ITU-R BS.1770-4 / EBU R128: K-weighting (two biquads per channel), mean square in
    // 400 ms blocks with 75 % overlap, absolute gate -70 LUFS, relative gate -10 LU. Feed it interleaved
    // float samples (-1..1) as they come from the sound card's loopback capture.
    public sealed class LoudnessMeter
    {
        public const double AbsoluteGate = -70.0;
        public const double RelativeGate = -10.0;

        readonly int channels;
        readonly double[] weights;
        readonly Biquad[] shelf;
        readonly Biquad[] highPass;
        readonly int subBlockFrames;            // 100 ms
        readonly double[] subSum;               // per channel, this 100 ms
        int subFrames;
        readonly Queue<double> lastSubs = new Queue<double>();  // weighted mean squares of the last 4 sub-blocks
        readonly List<double> blocks = new List<double>();      // weighted mean square of each 400 ms block

        public int SampleRate { get; private set; }
        public int Channels { get { return channels; } }
        public long Frames { get; private set; }

        // channelWeights: BS.1770 weight per channel (1.0 front, 1.41 surround, 0 LFE). Null = DefaultWeights.
        public LoudnessMeter(int sampleRate, int channels, double[] channelWeights = null)
        {
            if (sampleRate < 8000) throw new ArgumentOutOfRangeException("sampleRate");
            if (channels < 1) throw new ArgumentOutOfRangeException("channels");
            SampleRate = sampleRate;
            this.channels = channels;
            weights = channelWeights ?? DefaultWeights(channels);
            if (weights.Length != channels) throw new ArgumentException("one weight per channel");

            shelf = new Biquad[channels];
            highPass = new Biquad[channels];
            for (int c = 0; c < channels; ++c)
            {
                shelf[c] = Biquad.KShelf(sampleRate);
                highPass[c] = Biquad.KHighPass(sampleRate);
            }
            subBlockFrames = sampleRate / 10;
            subSum = new double[channels];
        }

        // Weights for the usual Windows speaker order: FL FR FC LFE BL BR SL SR
        public static double[] DefaultWeights(int channels)
        {
            var w = new double[channels];
            for (int c = 0; c < channels; ++c)
            {
                if (channels <= 2 || c < 3) w[c] = 1.0;
                else if (c == 3) w[c] = 0.0;      // LFE is not counted
                else w[c] = 1.41;
            }
            return w;
        }

        public void Add(float[] interleaved, int frames)
        {
            Add(interleaved, 0, frames);
        }

        public void Add(float[] interleaved, int offset, int frames)
        {
            int i = offset;
            for (int f = 0; f < frames; ++f)
            {
                for (int c = 0; c < channels; ++c)
                {
                    double y = highPass[c].Process(shelf[c].Process(interleaved[i++]));
                    subSum[c] += y * y;
                }
                if (++subFrames == subBlockFrames)
                    EndSubBlock();
            }
            Frames += frames;
        }

        void EndSubBlock()
        {
            double z = 0;
            for (int c = 0; c < channels; ++c)
            {
                z += weights[c] * subSum[c] / subFrames;
                subSum[c] = 0;
            }
            subFrames = 0;
            lastSubs.Enqueue(z);
            if (lastSubs.Count > 4)
                lastSubs.Dequeue();
            if (lastSubs.Count == 4)
                blocks.Add(lastSubs.Average());
        }

        public int BlockCount { get { return blocks.Count; } }

        static double ToLufs(double meanSquare)
        {
            return meanSquare <= 0 ? double.NegativeInfinity : -0.691 + 10.0 * Math.Log10(meanSquare);
        }

        // Integrated loudness in LUFS, or -infinity when nothing is above the gates (silence).
        public double Integrated()
        {
            int gatedCount;
            return Integrated(out gatedCount);
        }

        // gatedBlocks: how many 400 ms blocks counted (100 ms apart), a measure of how much sound there was
        public double Integrated(out int gatedBlocks)
        {
            var abs = blocks.Where(z => ToLufs(z) > AbsoluteGate).ToList();
            gatedBlocks = 0;
            if (abs.Count == 0)
                return double.NegativeInfinity;
            double relGate = ToLufs(abs.Average()) + RelativeGate;
            var rel = abs.Where(z => ToLufs(z) > relGate).ToList();
            gatedBlocks = rel.Count;
            if (rel.Count == 0)
                return double.NegativeInfinity;
            return ToLufs(rel.Average());
        }

        // Second-order IIR filter (direct form I)
        sealed class Biquad
        {
            readonly double b0, b1, b2, a1, a2;
            double x1, x2, y1, y2;

            Biquad(double b0, double b1, double b2, double a1, double a2)
            {
                this.b0 = b0; this.b1 = b1; this.b2 = b2; this.a1 = a1; this.a2 = a2;
            }

            public double Process(double x)
            {
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }

            // Stage 1, the high shelf (head model). Coefficients for any rate, as libebur128 works them out;
            // at 48 kHz they are the ones printed in BS.1770.
            public static Biquad KShelf(int fs)
            {
                double f0 = 1681.974450955533, G = 3.999843853973347, Q = 0.7071752369554196;
                double K = Math.Tan(Math.PI * f0 / fs);
                double Vh = Math.Pow(10.0, G / 20.0);
                double Vb = Math.Pow(Vh, 0.4996667741545416);
                double a0 = 1.0 + K / Q + K * K;
                return new Biquad(
                    (Vh + Vb * K / Q + K * K) / a0,
                    2.0 * (K * K - Vh) / a0,
                    (Vh - Vb * K / Q + K * K) / a0,
                    2.0 * (K * K - 1.0) / a0,
                    (1.0 - K / Q + K * K) / a0);
            }

            // Stage 2, the RLB high-pass
            public static Biquad KHighPass(int fs)
            {
                double f0 = 38.13547087602444, Q = 0.5003270373238773;
                double K = Math.Tan(Math.PI * f0 / fs);
                double a0 = 1.0 + K / Q + K * K;
                return new Biquad(1.0, -2.0, 1.0, 2.0 * (K * K - 1.0) / a0, (1.0 - K / Q + K * K) / a0);
            }

            public double[] Coefficients() { return new[] { b0, b1, b2, a1, a2 }; }
        }

        // for the tests: stage coefficients at a rate
        public static double[] ShelfCoefficients(int fs) { return Biquad.KShelf(fs).Coefficients(); }
        public static double[] HighPassCoefficients(int fs) { return Biquad.KHighPass(fs).Coefficients(); }
    }
}
