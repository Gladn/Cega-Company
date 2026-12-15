using System;

namespace CEGACompany
{
    internal enum BaboonMood
    {
        Vanilla = 0,
        Hesitation = 1,
        Retreat = 2,
        Panic = 3
    }

    internal struct BaboonFear
    {
        internal float Level;
        internal float SilentFor;
        internal BaboonMood Mood;
    }

    internal static class BaboonFearMath
    {
        internal const float DefaultResistance = 0.45f;
        internal const float DefaultDistance = 20f;
        internal const float HesitationEnter = 0.22f;
        internal const float RetreatEnter = 0.45f;
        internal const float PanicEnter = 0.75f;
        internal const float HesitationExit = 0.15f;
        internal const float RetreatExit = 0.35f;
        internal const float PanicExit = 0.65f;
        internal const float RisePerSecond = 2f;
        internal const float DecayPerSecond = 0.15f;
        internal const float MemorySeconds = 3f;

        internal static float Target(float loudness, float distance, int packSize, float resistance, float maxDistance)
        {
            if (float.IsNaN(loudness) || float.IsInfinity(loudness) || float.IsNaN(distance) || float.IsInfinity(distance) || float.IsNaN(resistance) || float.IsInfinity(resistance) || float.IsNaN(maxDistance) || float.IsInfinity(maxDistance) || maxDistance <= 0f || resistance < 0f) return 0f;
            float level = Clamp01(loudness);
            float span = distance < 0f ? 0f : distance / maxDistance;
            float falloff = Clamp01(1f - span * span);
            int others = packSize < 1 ? 0 : packSize - 1;
            float resist = 1f + others * resistance;
            if (resist <= 0f) return 0f;
            return Clamp01(level * (float)Math.Sqrt(level) * falloff / resist);
        }

        internal static void Advance(ref BaboonFear fear, float target, float dt, float rise, float decay, float memory)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;
            if (float.IsNaN(target) || float.IsInfinity(target)) target = 0f;
            target = Clamp01(target);
            if (float.IsNaN(fear.Level) || float.IsInfinity(fear.Level)) fear.Level = 0f;
            if (target > fear.Level) fear.Level = Math.Min(target, fear.Level + Math.Max(0f, rise) * dt);
            else if (target > 0.0001f) fear.Level = Math.Max(target, fear.Level - Math.Max(0f, decay) * dt);
            else
            {
                fear.SilentFor += dt;
                if (fear.SilentFor >= memory) fear.Level = Math.Max(0f, fear.Level - Math.Max(0f, decay) * dt);
            }
            if (target > 0.0001f) fear.SilentFor = 0f;
            fear.Level = Clamp01(fear.Level);
            fear.Mood = MoodFor(fear.Mood, fear.Level);
        }

        internal static BaboonMood MoodFor(BaboonMood current, float level)
        {
            if (float.IsNaN(level) || float.IsInfinity(level)) return BaboonMood.Vanilla;
            if (level >= PanicEnter) return BaboonMood.Panic;
            if (current == BaboonMood.Panic && level >= PanicExit) return BaboonMood.Panic;
            if (level >= RetreatEnter) return BaboonMood.Retreat;
            if (current == BaboonMood.Retreat && level >= RetreatExit) return BaboonMood.Retreat;
            if (level >= HesitationEnter) return BaboonMood.Hesitation;
            if (current == BaboonMood.Hesitation && level >= HesitationExit) return BaboonMood.Hesitation;
            return BaboonMood.Vanilla;
        }

        static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
