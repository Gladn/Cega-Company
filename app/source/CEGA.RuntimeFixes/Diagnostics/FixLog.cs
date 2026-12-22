using System.Collections.Generic;
using BepInEx.Logging;

namespace CEGACompany
{
    internal static class FixLog
    {
        private static readonly HashSet<string> warnings = new HashSet<string>();
        private static ManualLogSource log;

        internal static void Initialize(ManualLogSource logger)
        {
            warnings.Clear();
            log = logger;
        }

        internal static void WarnLimited(string key, string message)
        {
            if (warnings.Count < 256) Warn(key, message);
        }

        internal static void Warn(string key, string message)
        {
            if (warnings.Add(key)) log.LogWarning(message);
        }
    }
}
