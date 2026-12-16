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

    internal struct BaboonBands
    {
        internal float HesitationEnter;
        internal float RetreatEnter;
        internal float PanicEnter;
        internal float HesitationExit;
        internal float RetreatExit;
        internal float PanicExit;

        internal static BaboonBands Stock()
        {
            BaboonBands bands = new BaboonBands();
            bands.HesitationEnter = BaboonFearMath.HesitationEnter;
            bands.RetreatEnter = BaboonFearMath.RetreatEnter;
            bands.PanicEnter = BaboonFearMath.PanicEnter;
            bands.HesitationExit = BaboonFearMath.HesitationExit;
            bands.RetreatExit = BaboonFearMath.RetreatExit;
            bands.PanicExit = BaboonFearMath.PanicExit;
            return bands;
        }
    }

    internal struct BaboonVoiceTuning
    {
        internal float MaxDistance;
        internal float PackRadius;
        internal float Resistance;
        internal float Sensitivity;
        internal float NoiseFloor;
        internal float Memory;
        internal float Rise;
        internal float Decay;
        internal float UpdateInterval;
        internal float PackRefresh;
        internal BaboonBands Bands;

        internal static BaboonVoiceTuning Stock()
        {
            BaboonVoiceTuning tuning = new BaboonVoiceTuning();
            tuning.MaxDistance = BaboonFearMath.DefaultDistance;
            tuning.PackRadius = 15f;
            tuning.Resistance = BaboonFearMath.DefaultResistance;
            tuning.Sensitivity = 1f;
            tuning.NoiseFloor = 0f;
            tuning.Memory = BaboonFearMath.MemorySeconds;
            tuning.Rise = BaboonFearMath.RisePerSecond;
            tuning.Decay = BaboonFearMath.DecayPerSecond;
            tuning.UpdateInterval = 0.2f;
            tuning.PackRefresh = 1f;
            tuning.Bands = BaboonBands.Stock();
            return tuning;
        }
    }

    internal struct BaboonPace
    {
        internal bool Held;
        internal float Baseline;
        internal float Applied;

        internal float Next(float current, bool slow)
        {
            if (float.IsNaN(current) || float.IsInfinity(current) || current < 0f) return current;
            if (!slow)
            {
                if (Held && Close(current, Applied)) current = Baseline;
                Held = false;
                return current;
            }
            if (!Held || (!Close(current, Applied) && !Close(current, Baseline)))
            {
                Baseline = current;
                Applied = current * 0.7f;
            }
            Held = true;
            return Applied;
        }

        static bool Close(float left, float right)
        {
            float gap = left - right;
            if (gap < 0f) gap = -gap;
            return gap <= 0.05f;
        }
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
        internal const float Tie = 0.02f;

        internal static float Target(float loudness, float distance, int packSize, float resistance, float maxDistance)
        {
            if (Invalid(loudness) || Invalid(distance) || Invalid(resistance) || Invalid(maxDistance) || maxDistance <= 0f || resistance < 0f) return 0f;
            float level = Clamp01(loudness);
            float span = distance < 0f ? 0f : distance / maxDistance;
            float falloff = Clamp01(1f - span * span);
            int others = packSize < 1 ? 0 : packSize - 1;
            float resist = 1f + others * resistance;
            if (resist <= 0f) return 0f;
            return Clamp01(level * (float)Math.Sqrt(level) * falloff / resist);
        }

        internal static float Normalize(float raw, float floor, float sensitivity)
        {
            if (Invalid(raw) || Invalid(floor) || Invalid(sensitivity) || sensitivity <= 0f || floor < 0f || floor >= 1f) return 0f;
            return Clamp01((raw - floor) / (1f - floor) * sensitivity);
        }

        internal static float Smooth(float previous, float sample, float dt)
        {
            if (Invalid(sample)) sample = 0f;
            if (Invalid(previous)) previous = 0f;
            if (sample >= previous) return sample;
            float step = dt > 0f ? dt / 0.4f : 0f;
            float fallen = previous - step;
            return fallen < sample ? sample : fallen;
        }

        internal static float Step(float elapsed)
        {
            if (Invalid(elapsed) || elapsed <= 0f) return 0f;
            return elapsed > 1f ? 1f : elapsed;
        }

        internal static void Advance(ref BaboonFear fear, float target, float dt, float rise, float decay, float memory)
        {
            Advance(ref fear, target, dt, rise, decay, memory, BaboonBands.Stock());
        }

        internal static void Advance(ref BaboonFear fear, float target, float dt, float rise, float decay, float memory, BaboonBands bands)
        {
            if (Invalid(dt) || dt <= 0f) return;
            if (Invalid(target)) target = 0f;
            target = Clamp01(target);
            if (Invalid(fear.Level)) fear.Level = 0f;
            if (Invalid(fear.SilentFor) || fear.SilentFor < 0f) fear.SilentFor = 0f;
            if (Invalid(rise) || rise < 0f) rise = 0f;
            if (Invalid(decay) || decay < 0f) decay = 0f;
            if (Invalid(memory) || memory < 0f) memory = 0f;
            if (target > fear.Level) fear.Level = Math.Min(target, fear.Level + rise * dt);
            else if (target > 0.0001f) fear.Level = Math.Max(target, fear.Level - decay * dt);
            else
            {
                float next = fear.SilentFor + dt;
                float overflow = fear.SilentFor >= memory ? dt : (next > memory ? next - memory : 0f);
                fear.SilentFor = next;
                if (overflow > 0f) fear.Level = Math.Max(0f, fear.Level - decay * overflow);
            }
            if (target > 0.0001f) fear.SilentFor = 0f;
            fear.Level = Clamp01(fear.Level);
            fear.Mood = MoodFor(fear.Mood, fear.Level, bands);
        }

        internal static BaboonMood MoodFor(BaboonMood current, float level)
        {
            return MoodFor(current, level, BaboonBands.Stock());
        }

        internal static BaboonMood MoodFor(BaboonMood current, float level, BaboonBands bands)
        {
            if (Invalid(level)) return BaboonMood.Vanilla;
            if (level >= bands.PanicEnter) return BaboonMood.Panic;
            if (current == BaboonMood.Panic && level >= bands.PanicExit) return BaboonMood.Panic;
            if (level >= bands.RetreatEnter) return BaboonMood.Retreat;
            if (current == BaboonMood.Retreat && level >= bands.RetreatExit) return BaboonMood.Retreat;
            if (level >= bands.HesitationEnter) return BaboonMood.Hesitation;
            if (current == BaboonMood.Hesitation && level >= bands.HesitationExit) return BaboonMood.Hesitation;
            return BaboonMood.Vanilla;
        }

        internal static int Best(float[] scores, int count, int previous)
        {
            if (scores == null || count < 1) return -1;
            if (count > scores.Length) count = scores.Length;
            int best = -1;
            float top = 0f;
            for (int index = 0; index < count; index++)
            {
                float score = scores[index];
                if (Invalid(score) || score <= 0.0001f) continue;
                if (best < 0 || score > top + Tie)
                {
                    top = score;
                    best = index;
                    continue;
                }
                float gap = score - top;
                if (gap < 0f) gap = -gap;
                if (gap > Tie) continue;
                if (index == previous || (best != previous && index < best))
                {
                    top = score;
                    best = index;
                }
            }
            return best;
        }

        internal static bool Due(float now, float nextAllowed, float movedSqr, bool entered)
        {
            if (now < nextAllowed && !entered) return false;
            if (entered) return true;
            return movedSqr >= 4f || now >= nextAllowed;
        }

        internal static BaboonVoiceTuning Sanitize(BaboonVoiceTuning raw, out bool replaced)
        {
            BaboonVoiceTuning stock = BaboonVoiceTuning.Stock();
            replaced = false;
            if (!Range(raw.MaxDistance, 1f, 100f) || !Range(raw.PackRadius, 1f, 100f) || !Range(raw.Resistance, 0f, 10f)) replaced = true;
            if (!Open(raw.Sensitivity, 0f, 10f) || !Floor(raw.NoiseFloor)) replaced = true;
            if (!Range(raw.Memory, 0f, 30f) || !Open(raw.Rise, 0f, 10f) || !Open(raw.Decay, 0f, 10f)) replaced = true;
            if (!Range(raw.UpdateInterval, 0.1f, 1f) || !Range(raw.PackRefresh, 0.2f, 5f)) replaced = true;
            BaboonBands bands = raw.Bands;
            if (!Unit(bands.HesitationExit) || !Unit(bands.HesitationEnter) || !Unit(bands.RetreatExit) || !Unit(bands.RetreatEnter) || !Unit(bands.PanicExit) || !Unit(bands.PanicEnter)) replaced = true;
            if (!(bands.HesitationExit < bands.HesitationEnter && bands.HesitationEnter < bands.RetreatExit && bands.RetreatExit < bands.RetreatEnter && bands.RetreatEnter < bands.PanicExit && bands.PanicExit < bands.PanicEnter)) replaced = true;
            return replaced ? stock : raw;
        }

        static bool Invalid(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value);
        }

        static bool Range(float value, float low, float high)
        {
            return !Invalid(value) && value >= low && value <= high;
        }

        static bool Open(float value, float low, float high)
        {
            return !Invalid(value) && value > low && value <= high;
        }

        static bool Floor(float value)
        {
            return !Invalid(value) && value >= 0f && value < 1f;
        }

        static bool Unit(float value)
        {
            return !Invalid(value) && value >= 0f && value <= 1f;
        }

        internal static string Movement(bool voice, bool inRange, bool threshold, bool owner, bool onMesh, bool destination, bool moved)
        {
            if (!voice) return "no_voice";
            if (!inRange) return "out_of_range";
            if (!threshold) return "below_threshold";
            if (!owner) return "not_owner";
            if (!onMesh) return "off_mesh";
            if (!destination) return "path_rejected";
            if (!moved) return "no_movement";
            return "moved";
        }

        internal static string PathRead(bool pending, int status, bool moved)
        {
            if (pending) return "path_pending";
            if (status == 1) return "path_partial";
            if (status == 2) return "path_invalid";
            if (!moved) return "no_progress";
            return "moved";
        }

        static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
