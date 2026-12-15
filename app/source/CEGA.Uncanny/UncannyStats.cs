using System;
using System.Globalization;
using System.Text;

namespace CEGACompany
{
    public static class UncannyStats
    {
        public static int Planned;
        public static int Played;
        public static int Bait;
        public static int Phantoms;
        public static int NavFails;
        public static int AdapterErrors;
        public static int Unsupported;
        public static int Profiles;
        public static int SkipGate;
        public static int SkipInterval;
        public static int SkipClip;
        public static int SkipArbiter;
        public static float SchedulerMs;
        static readonly int[] GateCounts = new int[(int)HorrorGateReason.NoIntensity + 1];

        public static void RecordGate(HorrorGateReason reason)
        {
            SkipGate++;
            GateCounts[(int)reason]++;
        }

        public static string Summary()
        {
            var gates = new StringBuilder();
            for (int i = 1; i < GateCounts.Length; i++)
                if (GateCounts[i] != 0) gates.Append(' ').Append((HorrorGateReason)i).Append('=').Append(GateCounts[i]);
            return "uncanny planned=" + Planned
                + " played=" + Played
                + " bait=" + Bait
                + " phantoms=" + Phantoms
                + " skipGate=" + SkipGate
                + " skipInterval=" + SkipInterval
                + " skipClip=" + SkipClip
                + " skipArbiter=" + SkipArbiter
                + " navFail=" + NavFails
                + " adapters=" + AdapterErrors
                + " profiles=" + Profiles
                + " schedulerMs=" + SchedulerMs.ToString("0.00", CultureInfo.InvariantCulture)
                + " gateCumulative:" + gates;
        }

        public static void Clear()
        {
            Planned = 0;
            Played = 0;
            Bait = 0;
            Phantoms = 0;
            NavFails = 0;
            AdapterErrors = 0;
            Unsupported = 0;
            Profiles = 0;
            SkipGate = 0;
            SkipInterval = 0;
            SkipClip = 0;
            SkipArbiter = 0;
            SchedulerMs = 0f;
            Array.Clear(GateCounts, 0, GateCounts.Length);
        }
    }
}
