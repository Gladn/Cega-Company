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

        internal sealed class SpeechWindow
        {
            public int Present;
            public int Due;
            public int Allowed;
            public int Denied;
            public int Started;
            public string Last = "none";

            public int Selected;
            public void See() { Present++; }
            public void Deny(string reason) { Denied++; Last = reason ?? "none"; }
            public void Allow() { Due++; Allowed++; }
            public void Select(string profile) { Selected++; Last = profile ?? "none"; }
            public void Start(string profile) { Started++; Last = profile ?? "none"; }
            public void Reset() { Present = 0; Due = 0; Allowed = 0; Denied = 0; Selected = 0; Started = 0; }
        }

        internal static readonly SpeechWindow Speech = new SpeechWindow();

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

        internal struct Gate
        {
            public bool Known;
            public bool Stalking;
            public bool Attacking;
        }

        internal const int AngerMode = 1;
        internal const int Kill = 2;
        internal const int Carry = 4;
        internal const int Meter = 8;
        internal const int Haunting = 16;
        internal const int Approached = 32;
        internal const int Cling = 64;
        internal const int Dropping = 128;
        internal const int Chasing = 256;

        internal static Gate Read(string typeName, int present, int flags, float angerMeter)
        {
            Gate gate = new Gate();
            string profile = Profile(typeName);
            if (profile == "Stealth" && (Contains(typeName, "Flowerman") || Contains(typeName, "Bracken")))
            {
                if ((present & (AngerMode | Kill | Carry | Meter)) != (AngerMode | Kill | Carry | Meter)) return gate;
                gate.Known = true;
                gate.Attacking = Has(flags, AngerMode) || Has(flags, Kill) || Has(flags, Carry);
                gate.Stalking = !gate.Attacking && angerMeter > 0f;
            }
            else if (profile == "Stealth" && (Contains(typeName, "DressGirl") || Contains(typeName, "Ghost")))
            {
                if ((present & (Haunting | Approached)) != (Haunting | Approached)) return gate;
                gate.Known = true;
                gate.Attacking = Has(flags, Approached);
                gate.Stalking = Has(flags, Haunting) && !gate.Attacking;
            }
            else if (profile == "Stealth" && (Contains(typeName, "Centipede") || Contains(typeName, "Snare")))
            {
                if ((present & (Cling | Dropping | Chasing)) != (Cling | Dropping | Chasing)) return gate;
                gate.Known = true;
                gate.Attacking = Has(flags, Cling) || Has(flags, Dropping);
                gate.Stalking = !gate.Attacking && Has(flags, Chasing);
            }
            else if (profile == "Aggressive")
            {
                if ((present & Chasing) != Chasing) return gate;
                gate.Known = true;
                gate.Attacking = Has(flags, Chasing) || Has(flags, Kill);
            }
            return gate;
        }

        static bool Has(int flags, int bit)
        {
            return (flags & bit) == bit;
        }

        internal static float AdjustVoiceInterval(string profile, float unit, bool profilesEnabled, float legacyMin, float legacyMax)
        {
            if (!profilesEnabled) return Span(legacyMin, legacyMax, unit);
            return Gap(profile, unit);
        }

        static float Span(float min, float max, float unit)
        {
            if (float.IsNaN(min) || float.IsInfinity(min)) min = 5f;
            if (float.IsNaN(max) || float.IsInfinity(max)) max = min;
            if (min < 5f) min = 5f;
            if (min > 300f) min = 300f;
            if (max < 5f) max = 5f;
            if (max > 300f) max = 300f;
            if (max < min) max = min;
            if (float.IsNaN(unit) || float.IsInfinity(unit) || unit < 0f) unit = 0f;
            if (unit > 1f) unit = 1f;
            return min + (max - min) * unit;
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
            else if (profile == "Silent") return 300f;
            else { min = NeutralMin; max = NeutralMax; }
            return min + (max - min) * unit;
        }

        static bool Contains(string typeName, string token)
        {
            return typeName.IndexOf(token, StringComparison.Ordinal) >= 0;
        }
    }
}
