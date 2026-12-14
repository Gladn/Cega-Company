using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using NAudio.Wave;

namespace CEGACompany
{
    internal static class LocalVoiceCapture
    {
        private sealed class Chunk
        {
            public int Rate;
            public float[] Samples;
        }

        private static readonly object gate = new object();
        private static readonly Queue<Chunk> pending = new Queue<Chunk>();
        private static float[] buffer;
        private static int used, rate;
        private static long lastSample;
        private static bool allowed;

        internal static void Install(Harmony harmony)
        {
            Type encoder = typeof(Dissonance.DissonanceComms).Assembly.GetType("Dissonance.Audio.Capture.EncoderPipeline");
            if (encoder == null) throw new MissingMemberException("Dissonance encoder was not found.");
            var receive = AccessTools.Method(encoder, "ReceiveMicrophoneData",
                new[] { typeof(ArraySegment<float>), typeof(WaveFormat) });
            if (receive == null) throw new MissingMethodException("Dissonance encoder input was not found.");
            harmony.Patch(receive, postfix: new HarmonyMethod(typeof(LocalVoiceCapture), "CaptureTransmitted"));
        }

        private static void CaptureTransmitted(ArraySegment<float> __0, WaveFormat __1,
            bool ____stopped, bool ____stopping, bool ____disposed)
        {
            // Only the active outgoing encoder receives these frames. Remote voices,
            // microphone tests and other playback never pass through it.
            if (!____stopped && !____stopping && !____disposed && __1 != null && __1.Channels == 1)
                AddSamples(__0, __1.SampleRate, Stopwatch.GetTimestamp());
        }

        internal static void AddSamples(ArraySegment<float> samples, int frequency, long now)
        {
            if (samples.Count == 0 || frequency < 8000 || frequency > 96000) return;
            lock (gate)
            {
                if (!allowed) return;
                if (rate != frequency || now - lastSample >= Stopwatch.Frequency / 2)
                    FinishChunk();
                if (rate != frequency)
                {
                    rate = frequency;
                    buffer = new float[frequency * 6];
                }
                lastSample = now;
                int offset = 0;
                while (offset < samples.Count)
                {
                    int take = Math.Min(buffer.Length - used, samples.Count - offset);
                    Array.Copy(samples.Array, samples.Offset + offset, buffer, used, take);
                    used += take;
                    offset += take;
                    if (used == buffer.Length) FinishChunk();
                }
            }
        }

        internal static void Drain(bool acceptMore, bool flush, long now)
        {
            Chunk[] ready;
            lock (gate)
            {
                allowed = acceptMore;
                if (flush || !acceptMore || now - lastSample >= Stopwatch.Frequency / 2) FinishChunk();
                if (pending.Count == 0) return;
                ready = pending.ToArray();
                pending.Clear();
            }
            int saved = 0;
            foreach (Chunk chunk in ready)
                saved += VoiceLibrary.Capture(chunk.Samples, chunk.Rate, VoiceLibrary.LocalPeer, DateTime.UtcNow.Ticks);
            if (saved > 0) VoiceLibrary.ReportCapture(saved);
        }

        internal static void Discard()
        {
            lock (gate)
            {
                allowed = false;
                used = 0;
                pending.Clear();
            }
        }

        private static void FinishChunk()
        {
            if (rate > 0 && used >= rate * 3 / 2)
            {
                if (pending.Count == 4) pending.Dequeue();
                var samples = new float[used];
                Array.Copy(buffer, samples, used);
                pending.Enqueue(new Chunk { Rate = rate, Samples = samples });
            }
            used = 0;
        }
    }
}
