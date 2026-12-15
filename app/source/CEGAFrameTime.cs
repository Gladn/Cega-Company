using System;

namespace CEGACompany
{
    internal struct FrameWindow
    {
        internal bool Valid;
        internal int Samples;
        internal float Seconds;
        internal int Fps;
        internal int LowFps;
        internal int P95Ms;
        internal int P99Ms;
        internal int Filtered;
        internal int Overflow;
    }

    internal struct MemoryReading
    {
        internal bool WorkingSetKnown;
        internal long WorkingSetBytes;
        internal bool ManagedKnown;
        internal long ManagedBytes;
    }

    // 8192 frames cover 30 seconds at 240 FPS. A higher rate drops the oldest
    // frame before the time window ends and counts it as overflow; that shorter
    // window is not reported as a full 30 seconds.
    internal sealed class FrameTimeCollector
    {
        internal const int Capacity = 8192;
        internal const float WindowSeconds = 30f;
        readonly float[] samples = new float[Capacity];
        readonly float[] workspace = new float[Capacity];
        int head;
        int count;
        float seconds;
        int filtered;
        int overflow;

        internal int Count { get { return count; } }

        internal void Add(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
            {
                filtered++;
                return;
            }
            if (count == Capacity)
            {
                seconds -= samples[head];
                head++;
                if (head == Capacity) head = 0;
                count--;
                overflow++;
            }
            samples[(head + count) % Capacity] = dt;
            count++;
            seconds += dt;
            while (count > 1 && seconds > WindowSeconds)
            {
                seconds -= samples[head];
                head++;
                if (head == Capacity) head = 0;
                count--;
            }
        }

        internal FrameWindow Take()
        {
            FrameWindow window = new FrameWindow();
            window.Filtered = filtered;
            window.Overflow = overflow;
            window.Samples = count;
            window.Seconds = seconds;
            if (count == 0)
            {
                Reset();
                return window;
            }
            for (int i = 0; i < count; i++) workspace[i] = samples[(head + i) % Capacity];
            Array.Sort(workspace, 0, count);
            float sum = 0f;
            for (int i = 0; i < count; i++) sum += workspace[i];
            float average = sum / count;
            int worst = count / 100;
            if (worst < 1) worst = 1;
            float worstSum = 0f;
            for (int i = count - worst; i < count; i++) worstSum += workspace[i];
            float low = worstSum / worst;
            window.Valid = true;
            window.Fps = average <= 0.0001f ? 0 : (int)(1f / average);
            window.LowFps = low <= 0.0001f ? 0 : (int)(1f / low);
            window.P95Ms = (int)(workspace[(count * 95) / 100] * 1000f);
            window.P99Ms = (int)(workspace[(count * 99) / 100] * 1000f);
            Reset();
            return window;
        }

        void Reset()
        {
            head = 0;
            count = 0;
            seconds = 0f;
            filtered = 0;
            overflow = 0;
        }
    }

    internal static class PerformanceFormat
    {
        internal static string Text(FrameWindow window, MemoryReading memory)
        {
            string fps = window.Valid ? window.Fps.ToString() : "unavailable";
            string low = window.Valid ? window.LowFps.ToString() : "unavailable";
            string p95 = window.Valid ? window.P95Ms.ToString() : "unavailable";
            string p99 = window.Valid ? window.P99Ms.ToString() : "unavailable";
            string ram = memory.WorkingSetKnown ? Mib(memory.WorkingSetBytes) : "unavailable";
            string managed = memory.ManagedKnown ? Mib(memory.ManagedBytes) : "unavailable";
            return "fps=" + fps + " low=" + low + " p95ms=" + p95 + " p99ms=" + p99
                + " samples=" + window.Samples.ToString()
                + " seconds=" + window.Seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                + " filtered=" + window.Filtered.ToString()
                + " overflow=" + window.Overflow.ToString()
                + " ram=" + ram + " managed=" + managed;
        }

        internal static string Mib(long bytes)
        {
            if (bytes < 0) return "unavailable";
            return (bytes / (1024L * 1024L)).ToString();
        }
    }
}
