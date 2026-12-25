using System;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): measures what a sound card plays (all programs together: the table, PuP, B2S), with
    // WASAPI loopback capture, into a BS.1770 loudness meter. NAudio runs the capture on its own thread.
    public sealed class LoudnessCapture : IDisposable
    {
        readonly object locker = new object();
        WasapiLoopbackCapture capture;
        LoudnessMeter meter;
        readonly bool isFloat;
        readonly int bytesPerSample;
        readonly int channels;
        float[] buffer = new float[0];

        public string Format { get; private set; }
        public string Error { get; private set; }

        public LoudnessCapture(string deviceId)
        {
            var enumerator = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            MMDevice device = enumerator.GetDevice(deviceId);
            capture = new WasapiLoopbackCapture(device);
            WaveFormat wf = capture.WaveFormat;
            channels = wf.Channels;
            bytesPerSample = wf.BitsPerSample / 8;
            var wfx = wf as WaveFormatExtensible;
            isFloat = wf.Encoding == WaveFormatEncoding.IeeeFloat
                || (wfx != null && wfx.SubFormat == NAudio.Dmo.AudioMediaSubtypes.MEDIASUBTYPE_IEEE_FLOAT);
            Format = wf.SampleRate + " Hz, " + channels + " channels, " + wf.BitsPerSample + " bit" + (isFloat ? " float" : "");
            if (!isFloat && bytesPerSample != 2 && bytesPerSample != 3 && bytesPerSample != 4)
                throw new NotSupportedException("sound format not supported: " + Format);

            meter = new LoudnessMeter(wf.SampleRate, channels);
            capture.DataAvailable += OnData;
            capture.RecordingStopped += (s, e) => { if (e.Exception != null) Error = e.Exception.Message; };
            capture.StartRecording();
        }

        void OnData(object sender, WaveInEventArgs e)
        {
            int samples = e.BytesRecorded / bytesPerSample;
            int frames = samples / channels;
            if (frames <= 0)
                return;
            if (buffer.Length < frames * channels)
                buffer = new float[frames * channels];

            byte[] b = e.Buffer;
            int n = frames * channels;
            if (isFloat && bytesPerSample == 4)
                Buffer.BlockCopy(b, 0, buffer, 0, n * 4);
            else if (isFloat && bytesPerSample == 8)
            {
                for (int i = 0; i < n; ++i) buffer[i] = (float)BitConverter.ToDouble(b, i * 8);
            }
            else if (bytesPerSample == 2)
            {
                for (int i = 0; i < n; ++i) buffer[i] = BitConverter.ToInt16(b, i * 2) / 32768f;
            }
            else if (bytesPerSample == 3)
            {
                for (int i = 0; i < n; ++i)
                {
                    int v = (b[i * 3] << 8) | (b[i * 3 + 1] << 16) | (b[i * 3 + 2] << 24);
                    buffer[i] = (v >> 8) / 8388608f;
                }
            }
            else
            {
                for (int i = 0; i < n; ++i) buffer[i] = BitConverter.ToInt32(b, i * 4) / 2147483648f;
            }

            lock (locker)
            {
                if (meter != null)
                    meter.Add(buffer, frames);
            }
        }

        // seconds of sound captured so far (the card sends nothing while it plays nothing)
        public double Seconds
        {
            get { lock (locker) return meter == null ? 0 : (double)meter.Frames / meter.SampleRate; }
        }

        // current integrated loudness (LUFS, -infinity for silence) and how many 400 ms blocks counted
        public double Loudness(out int gatedBlocks)
        {
            lock (locker)
            {
                if (meter == null) { gatedBlocks = 0; return double.NegativeInfinity; }
                return meter.Integrated(out gatedBlocks);
            }
        }

        // start a new measurement on the running capture
        public void Restart()
        {
            lock (locker)
                meter = new LoudnessMeter(meter.SampleRate, meter.Channels);
        }

        public void Dispose()
        {
            WasapiLoopbackCapture c = capture;
            capture = null;
            if (c != null)
            {
                try { c.StopRecording(); } catch { }
                try { c.Dispose(); } catch { }
            }
        }
    }
}
