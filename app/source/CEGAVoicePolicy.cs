using System;

namespace CEGACompany
{
    internal static class VoicePolicy
    {
        internal const float StealthMin = 120f;
        internal const float StealthMax = 240f;
        internal const float SocialMin = 25f;
        internal const float SocialMax = 60f;
        internal const float AggressiveMin = 60f;
        internal const float AggressiveMax = 120f;
        internal const float ImpersonatorMin = 15f;
        internal const float ImpersonatorMax = 40.91f;
        internal const float NeutralMin = 27.27f;
        internal const float NeutralMax = 63.64f;

        internal static string Profile(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return "Neutral";
            if (Contains(typeName, "Masked")) return "Impersonator";
            if (Contains(typeName, "Flowerman") || Contains(typeName, "Bracken") || Contains(typeName, "DressGirl") || Contains(typeName, "Centipede")) return "Stealth";
            if (Contains(typeName, "HoarderBug") || Contains(typeName, "Baboon")) return "Social";
            if (Contains(typeName, "Crawler") || Contains(typeName, "ForestGiant") || Contains(typeName, "Nutcracker")) return "Aggressive";
            if (Contains(typeName, "Blob") || Contains(typeName, "Hydrogere") || Contains(typeName, "ButlerBees") || Contains(typeName, "RedLocust") || Contains(typeName, "DocileLocust") || Contains(typeName, "Doublewing") || Contains(typeName, "FlowerSnake") || Contains(typeName, "Puffer") || Contains(typeName, "BushWolf") || Contains(typeName, "ClaySurgeon") || Contains(typeName, "SandWorm") || Contains(typeName, "GiantKiwi")) return "Silent";
            return "Neutral";
        }

        internal static bool HumanSpeech(string profile)
        {
            return profile != "Silent";
        }

        internal static bool MayStart(string profile, bool stateKnown, bool stalking, bool attacking, bool baitPlaying)
        {
            if (!HumanSpeech(profile)) return false;
            if (profile == "Stealth")
            {
                if (!stateKnown || stalking || attacking || baitPlaying) return false;
            }
            if (profile == "Aggressive" && stateKnown && attacking) return false;
            return true;
        }

        internal static float Gap(string profile, float unit)
        {
            if (float.IsNaN(unit) || float.IsInfinity(unit)) unit = 0f;
            if (unit < 0f) unit = 0f;
            if (unit > 1f) unit = 1f;
            float min;
            float max;
            if (profile == "Stealth") { min = StealthMin; max = StealthMax; }
            else if (profile == "Social") { min = SocialMin; max = SocialMax; }
            else if (profile == "Aggressive") { min = AggressiveMin; max = AggressiveMax; }
            else if (profile == "Impersonator") { min = ImpersonatorMin; max = ImpersonatorMax; }
            else if (profile == "Silent") return 0f;
            else { min = NeutralMin; max = NeutralMax; }
            return min + (max - min) * unit;
        }

        static bool Contains(string typeName, string token)
        {
            return typeName.IndexOf(token, StringComparison.Ordinal) >= 0;
        }
    }
}
