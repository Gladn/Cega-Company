using System;

namespace CEGACompany
{
    public static class PlayerAct
    {
        public const int DefaultChancePercent = 65;
        public const float NoticeDistance = 12f;
        public const float PersonalSpace = 2.2f;

        public static bool Pretend(int seed, int networkId, int chancePercent)
        {
            if (chancePercent <= 0) return false;
            if (chancePercent >= 100) return true;
            uint mix = unchecked((uint)seed) * 2246822519u ^ unchecked((uint)networkId) * 3266489917u;
            return (mix % 100u) < (uint)chancePercent;
        }

        public static float Seconds(int seed, int networkId, bool pretend)
        {
            uint mix = unchecked((uint)seed) + unchecked((uint)networkId) * 16777619u;
            if (pretend) return 20f + (mix % 26u);
            return 6f + (mix % 5u);
        }
    }
}
