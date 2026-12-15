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
        public static int Profiles;
        public static int SkipGate;
        public static int SkipInterval;
        public static int SkipClip;
        public static int SkipArbiter;
        public static float SchedulerMs;

        public static string Summary()
        {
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
                + " schedulerMs=" + SchedulerMs.ToString("0.00");
        }

        public static void Clear()
        {
            Planned = 0;
            Played = 0;
            Bait = 0;
            Phantoms = 0;
            NavFails = 0;
            AdapterErrors = 0;
            Profiles = 0;
            SkipGate = 0;
            SkipInterval = 0;
            SkipClip = 0;
            SkipArbiter = 0;
            SchedulerMs = 0f;
        }
    }
}
