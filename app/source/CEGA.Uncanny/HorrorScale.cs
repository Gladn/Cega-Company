using System;

namespace CEGACompany
{
    public static class HorrorScale
    {
        public static float Normalize(float value, float min, float max, bool higherIsWorse)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return -1f;
            float span = max - min;
            if (span == 0f || float.IsNaN(span)) return -1f;
            float t = (value - min) / span;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            if (!higherIsWorse) t = 1f - t;
            return t;
        }

        public enum MoodStatus
        {
            Unavailable, Ready, PackageMissing, MemberMissing, InstanceWaiting, PlayerNotReady,
            RoundInactive, ReadFailed, InvalidNumber, RangeUnverified, OutOfRange
        }

        public struct MoodReading
        {
            public MoodStatus Status;
            public float Raw;
            public float Normalized;
            public bool Valid { get { return Status == MoodStatus.Ready; } }

            public static MoodReading Unknown(MoodStatus status)
            {
                MoodReading reading = new MoodReading();
                reading.Status = status;
                reading.Raw = float.NaN;
                reading.Normalized = -1f;
                return reading;
            }

            public static MoodReading FromRange(float raw, float min, float max)
            {
                if (float.IsNaN(raw) || float.IsInfinity(raw)) return Unknown(MoodStatus.InvalidNumber);
                float normalized = Normalize(raw, min, max, true);
                if (normalized < 0f) return Unknown(MoodStatus.InvalidNumber);
                if (raw < min - 0.0001f || raw > max + 0.0001f) return Unknown(MoodStatus.OutOfRange);
                MoodReading reading = new MoodReading();
                reading.Status = MoodStatus.Ready;
                reading.Raw = raw;
                reading.Normalized = normalized;
                return reading;
            }
        }

        public struct IntensityResult
        {
            public bool Available;
            public float Value;
            public int Level;
            public string Reason;

            public static IntensityResult Unavailable()
            {
                IntensityResult result = new IntensityResult();
                result.Reason = "intensity_unavailable";
                result.Level = -1;
                result.Value = -1f;
                return result;
            }

            public static IntensityResult From(MoodReading insanity, MoodReading fear)
            {
                if (!insanity.Valid && !fear.Valid) return Unavailable();
                float value = insanity.Valid && fear.Valid
                    ? 0.75f * insanity.Normalized + 0.25f * fear.Normalized
                    : (insanity.Valid ? insanity.Normalized : fear.Normalized);
                IntensityResult result = new IntensityResult();
                result.Available = true;
                result.Value = value;
                result.Level = HorrorScale.Level(value);
                result.Reason = result.Level <= 0 ? "below_threshold" : "ready";
                return result;
            }
        }

        public static string FearLine(MoodReading reading)
        {
            return FearLine(reading, "vanilla_fear", false);
        }

        public static string FearLine(MoodReading reading, string sourceKind, bool modPresent)
        {
            return FearLine(reading, sourceKind, modPresent, false, "unknown");
        }

        public static string FearLine(MoodReading reading, string sourceKind, bool modPresent, bool patchReady, string effects)
        {
            string status = reading.Status.ToString();
            if (string.IsNullOrEmpty(sourceKind)) sourceKind = "vanilla_fear";
            if (string.IsNullOrEmpty(effects)) effects = "unknown";
            string line = "CEGA outcome: Fear.SourceStatus op=fear-read stage=" + status + " reason=" + status + " sourceKind=" + sourceKind
                + " fearMod=" + (modPresent ? "present" : "absent") + " member=fearLevel owner=StartOfRound patch=" + (patchReady ? "ready" : "absent")
                + " effects=" + effects + " rangeMin=0 rangeMax=1 scaleVerified=false readStatus=" + status;
            if (reading.Valid) line += " fearRaw=" + Num(reading.Raw) + " fearNormalized=" + Num5(reading.Normalized);
            return line;
        }

        public static string InsanityLine(MoodReading reading)
        {
            string status = reading.Status.ToString();
            string line = "CEGA outcome: Insanity.SourceStatus op=insanity-read stage=" + status + " reason=" + status + " sourceKind=insanity_static member=Insanity owner=InsanityManager rangeMin=0 rangeMax=100 scaleVerified=false readStatus=" + status
                + " writer=AddInsanity decay=InsanityDecayOutdoor rate=InsanityRateInFacility attribution=observed_context";
            if (reading.Valid) line += " insanityRaw=" + Num(reading.Raw) + " insanityNormalized=" + Num5(reading.Normalized);
            return line;
        }

        public static string IntensityLine(IntensityResult result, int samples, int unavailable, int below)
        {
            if (samples < 0) samples = 0;
            if (unavailable < 0) unavailable = 0;
            if (below < 0) below = 0;
            return "CEGA outcome: Horror.IntensityWindow op=horror-intensity stage=" + result.Reason + " reason=" + result.Reason + " sampleCount=" + samples.ToString() + " unavailableCount=" + unavailable.ToString() + " belowCount=" + below.ToString();
        }

        public static string Num4(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0d) value = 0d;
            int scaled = (int)Math.Round(value * 10000d);
            int whole = scaled / 10000;
            int frac = scaled % 10000;
            string text = frac.ToString();
            while (text.Length < 4) text = "0" + text;
            return whole.ToString() + "." + text;
        }

        public static string Num(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return "0.00";
            int scaled = (int)Math.Round(value * 100f);
            if (scaled < 0) scaled = 0;
            int whole = scaled / 100;
            int frac = scaled % 100;
            return whole.ToString() + "." + (frac < 10 ? "0" : "") + frac.ToString();
        }

        public static string Num5(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return "null";
            int scaled = (int)Math.Round(value * 100000f);
            if (scaled < 0) scaled = 0;
            int whole = scaled / 100000;
            int frac = scaled % 100000;
            string text = frac.ToString();
            while (text.Length < 5) text = "0" + text;
            return whole.ToString() + "." + text;
        }

        public static string SlotState(bool present, bool active, bool enabled, bool playing, bool held, bool pending, bool expired)
        {
            if (!present) return "Missing";
            if (expired) return "Releasing";
            if (pending) return "WaitingPulse";
            if (playing && held) return "PlayingOwned";
            if (playing) return "PlayingUnowned";
            if (held) return "Reserved";
            if (!active || !enabled) return "WaitingReady";
            return "Free";
        }

        public static float Blend(float insanity, float fear)
        {
            bool hasInsanity = insanity >= 0f;
            bool hasFear = fear >= 0f;
            if (!hasInsanity && !hasFear) return -1f;
            if (!hasInsanity) return Clamp01(fear);
            if (!hasFear) return Clamp01(insanity);
            return Clamp01(0.75f * insanity + 0.25f * fear);
        }

        public static MoodReading ResolveFear(bool modPresent, bool memberPresent, bool numberOk, float raw)
        {
            if (!modPresent) return MoodReading.Unknown(MoodStatus.PackageMissing);
            if (!memberPresent) return MoodReading.Unknown(MoodStatus.MemberMissing);
            if (!numberOk) return MoodReading.Unknown(MoodStatus.InvalidNumber);
            return MoodReading.FromRange(raw, 0f, 1f);
        }

        public static int Level(float intensity)
        {
            if (intensity < 0f) return -1;
            if (intensity < 0.20f) return 0;
            if (intensity < 0.40f) return 1;
            if (intensity < 0.60f) return 2;
            if (intensity < 0.80f) return 3;
            return 4;
        }

        static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }

    // Local, round-scoped residual fear. No Unity or network dependencies.
    public sealed class StressAccumulator
    {
        public float Value { get; private set; }
        public int Stage { get; private set; }
        public int Shocks { get; private set; }
        public float RecoveryUntil { get; private set; }
        float previous = -1f;
        int generation = -1, player = -1;
        float lastShock = -1000f;
        bool panic, chased, damaged;

        public void Reset()
        {
            Value = 0f; Stage = 0; Shocks = 0; RecoveryUntil = 0f;
            previous = -1f; generation = -1; player = -1;
            lastShock = -1000f; panic = chased = damaged = false;
        }

        public bool Scope(int round, int playerId, bool active)
        {
            if (!active || generation != round || player != playerId)
            {
                Reset(); generation = round; player = playerId;
                return false;
            }
            return true;
        }

        public static float Bounded(float value, float fallback, float max)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Max(0f, Math.Min(max, value));
        }

        public static float Gap(float baseline, float stress, float strength)
        {
            return baseline * (1f - Bounded(stress, 0f, 1f) * Bounded(strength, 0.3f, 0.5f));
        }

        void Set(float value)
        {
            Value = Math.Max(0f, Math.Min(1f, value));
            while (Stage < 5 && Value >= Threshold(Stage + 1)) Stage++;
            while (Stage > 0 && Value < Threshold(Stage) - 0.05f) Stage--;
        }

        static float Threshold(int stage) { return stage == 5 ? 0.95f : stage * 0.2f; }

        // One shared refractory period prevents stacking correlated shock signals.
        public void Observe(float now, bool valid, float fear, bool chase, bool damage, float hold, float shockScale)
        {
            if (float.IsNaN(now) || float.IsInfinity(now)) return;
            bool nextPanic = valid && fear >= (panic ? 0.82f : 0.85f);
            float shock = Math.Max(nextPanic && !panic ? 0.15f : 0f,
                Math.Max(chase && !chased ? 0.05f : 0f, damage && !damaged ? 0.10f : 0f));
            if (valid) panic = nextPanic;
            chased = chase; damaged = damage;
            if (chase || damage || nextPanic) RecoveryUntil = Math.Max(RecoveryUntil, now + Bounded(hold, 20f, 120f));
            if (shock > 0f && now - lastShock >= 20f)
            {
                lastShock = now; Shocks++;
                Set(Value + shock * Bounded(shockScale, 1f, 3f));
            }
        }

        public void Sample(float now, int round, int playerId, bool active,
            bool valid, float fear, float recovery, bool threat, float gain = 1f)
        {
            Scope(round, playerId, active);
            if (!active || float.IsNaN(now) || float.IsInfinity(now) || now < 0f) return;
            if (previous >= 0f && now < previous) return;
            float dt = previous < 0f ? 0f : now - previous;
            previous = now;
            if (dt <= 0f || dt > 2f || !valid || float.IsNaN(fear)
                || float.IsInfinity(fear) || fear < 0f || fear > 1f) return;
            float rate = fear >= 0.85f ? 0.025f : fear >= 0.75f ? 0.015f :
                fear >= 0.50f ? 0.008f : fear >= 0.25f ? 0.004f :
                fear >= 0.10f ? 0.001f : 0f;
            rate *= Bounded(gain, 1f, 5f);
            if (fear < 0.10f && !threat && now >= RecoveryUntil)
                rate = -Bounded(recovery, 0f, 1f);
            Set(Value + rate * dt);
        }
    }

    public static class MoodPolicy
    {
        public const string Version = "mood-overhaul-v1";

        public static bool HallucinationsOpen(bool insanityValid, float insanity)
        {
            if (!insanityValid || float.IsNaN(insanity) || float.IsInfinity(insanity)) return false;
            return insanity >= 0.20f;
        }

        public static int NextFear(int held, float fear)
        {
            if (float.IsNaN(fear) || float.IsInfinity(fear) || fear < 0f) return held < 0 ? 0 : held;
            if (fear > 1f) fear = 1f;
            int state = held < 0 || held > 4 ? 0 : held;
            while (state < 4 && fear >= FearEnter(state + 1)) state++;
            while (state > 0 && fear < FearExit(state)) state--;
            return state;
        }

        static float FearEnter(int state)
        {
            if (state <= 1) return 0.01f;
            if (state == 2) return 0.25f;
            if (state == 3) return 0.50f;
            return 0.85f;
        }

        static float FearExit(int state)
        {
            if (state <= 1) return 0.005f;
            if (state == 2) return 0.22f;
            if (state == 3) return 0.47f;
            return 0.82f;
        }

        public static int Stage(float insanity)
        {
            if (float.IsNaN(insanity) || insanity < 0.20f) return 0;
            if (insanity < 0.40f) return 1;
            if (insanity < 0.60f) return 2;
            if (insanity < 0.80f) return 3;
            return 4;
        }

        public static float SampleGap(float insanity, float unit)
        {
            if (float.IsNaN(insanity) || insanity < 0.20f) return 0f;
            if (float.IsNaN(unit) || unit < 0f) unit = 0f;
            if (unit > 1f) unit = 1f;
            float low = 45f;
            float high = 90f;
            if (insanity >= 0.80f) { low = 8f; high = 25f; }
            else if (insanity >= 0.60f) { low = 15f; high = 35f; }
            else if (insanity >= 0.40f) { low = 25f; high = 50f; }
            return low + (high - low) * unit;
        }

        public static float AdjustedGap(float baseGap, bool fearValid, float fear)
        {
            if (float.IsNaN(baseGap) || float.IsInfinity(baseGap) || baseGap < 0f) baseGap = 0f;
            if (!fearValid || float.IsNaN(fear) || float.IsInfinity(fear)) return baseGap;
            if (fear < 0f) fear = 0f;
            if (fear > 1f) fear = 1f;
            return baseGap * (1f - 0.20f * fear);
        }

        public const int VoiceHorror = 4;
        public const float VoiceCooldown = 90f;

        public static bool IsVoiceHorror(int id)
        {
            return id >= HorrorEvents.GirlLaugh && id <= HorrorEvents.Crying;
        }

        public static int VoiceChance(float insanity)
        {
            if (insanity >= 0.90f) return 15;
            if (insanity >= 0.80f) return 12;
            if (insanity >= 0.60f) return 8;
            return insanity >= 0.45f ? 5 : 0;
        }

        public static int Channel(int id)
        {
            if (IsVoiceHorror(id)) return VoiceHorror;
            if (id == HorrorEvents.Run || id == HorrorEvents.Breath) return 1;
            if (HorrorEvents.Visual(id)) return 2;
            if (id >= 0 && id < HorrorEvents.Count) return 0;
            return -1;
        }

        public static float MinInsanity(int id)
        {
            if (id == HorrorEvents.GirlLaugh) return 0.45f;
            if (id == HorrorEvents.PossessedLaugh) return 0.80f;
            if (id == HorrorEvents.Crying) return 0.60f;
            if (id == HorrorEvents.Knocking) return 0.35f;
            if (id == HorrorEvents.MetalScrape) return 0.50f;
            if (id == HorrorEvents.Meow) return 0.25f;
            if (id == HorrorEvents.Run || id == HorrorEvents.Flash) return 0.35f;
            if (id == HorrorEvents.Radio) return 0.45f;
            if (id == HorrorEvents.Ladder || id == HorrorEvents.Crowbar) return 0.50f;
            if (id == HorrorEvents.Breath) return 0.60f;
            if (id == HorrorEvents.Shadow) return 0.40f;
            if (id == HorrorEvents.Silhouette) return 0.45f;
            if (id == HorrorEvents.Monster || id == HorrorEvents.Item) return 0.60f;
            if (id == HorrorEvents.Employee) return 0.70f;
            if (id == HorrorEvents.Vanish) return 0.80f;
            if (id == HorrorEvents.Footsteps || id == HorrorEvents.Door || id == HorrorEvents.Drop) return 0.20f;
            return 1.1f;
        }

        public static float Cooldown(int id)
        {
            if (id == HorrorEvents.GirlLaugh) return 120f;
            if (id == HorrorEvents.Crying) return 150f;
            if (id == HorrorEvents.PossessedLaugh) return 240f;
            if (id == HorrorEvents.MetalScrape) return 120f;
            if (id == HorrorEvents.Knocking) return 90f;
            if (id == HorrorEvents.Footsteps) return 20f;
            if (id == HorrorEvents.Run) return 35f;
            if (id == HorrorEvents.Monster) return 45f;
            return 8f;
        }

        public static int GroupWeight(int stage, int channel, bool sequence)
        {
            if (stage <= 0 || channel < 0 || channel > 3) return 0;
            if (channel == 3) return sequence && stage >= 4 ? 15 : 0;
            if (stage == 1) return channel == 0 ? 100 : 0;
            if (stage == 2) return channel == 0 ? 40 : channel == 1 ? 45 : 15;
            if (stage == 3) return channel == 0 ? 25 : channel == 1 ? 45 : 30;
            if (channel == 0) return 15;
            if (channel == 1) return 35;
            if (channel == 2) return 35;
            return 0;
        }

        public static int PickWeighted(float insanity, int roll, bool audio, bool visuals, int[] eligible, bool[] ready, int[] recent, float[] since, bool sequence)
        {
            if (eligible == null || ready == null || !HallucinationsOpen(true, insanity)) return -1;
            // Independent category gate: never renormalize voices when other assets are missing.
            uint random = unchecked((uint)roll);
            if (random % 100u < (uint)VoiceChance(insanity))
            {
                bool blocked = recent != null && recent.Length > 0 && IsVoiceHorror(recent[0]);
                for (int i = HorrorEvents.GirlLaugh; since != null && i <= HorrorEvents.Crying && i < since.Length; i++)
                    if (since[i] < VoiceCooldown) blocked = true;
                if (!blocked)
                {
                    int voices = Fill(VoiceHorror, insanity, audio, visuals, eligible, ready, recent, since, true);
                    if (voices > 0) return eligible[(int)((random / 100u) % (uint)voices)];
                }
            }
            int stage = Stage(insanity);
            int total = 0;
            int ambient = WeightFor(0, stage, insanity, audio, visuals, ready, recent, since, sequence);
            int psychological = WeightFor(1, stage, insanity, audio, visuals, ready, recent, since, sequence);
            int visual = WeightFor(2, stage, insanity, audio, visuals, ready, recent, since, sequence);
            int chained = WeightFor(3, stage, insanity, audio, visuals, ready, recent, since, sequence);
            total = ambient + psychological + visual + chained;
            if (total <= 0) return -1;
            roll = (int)(random / 100u);
            int pick = roll % total;
            int chosen = 0;
            if (pick >= ambient) chosen = 1;
            if (pick >= ambient + psychological) chosen = 2;
            if (pick >= ambient + psychological + visual) chosen = 3;
            int count = Fill(chosen, insanity, audio, visuals, eligible, ready, recent, since, true);
            if (count == 0) count = Fill(chosen, insanity, audio, visuals, eligible, ready, recent, since, false);
            if (count == 0) return -1;
            int index = (roll / total) % count;
            if (index < 0) index += count;
            return eligible[index];
        }

        static int WeightFor(int channel, int stage, float insanity, bool audio, bool visuals, bool[] ready, int[] recent, float[] since, bool sequence)
        {
            if (CountChannel(channel, insanity, audio, visuals, ready, recent, since, false) == 0) return 0;
            return GroupWeight(stage, channel, sequence && insanity >= 0.90f);
        }

        static int CountChannel(int channel, float insanity, bool audio, bool visuals, bool[] ready, int[] recent, float[] since, bool avoidRecent)
        {
            int count = 0;
            for (int i = 0; i < HorrorEvents.Count; i++)
                if (Accept(i, channel, insanity, audio, visuals, ready, recent, since, avoidRecent)) count++;
            return count;
        }

        static int Fill(int channel, float insanity, bool audio, bool visuals, int[] eligible, bool[] ready, int[] recent, float[] since, bool avoidRecent)
        {
            int count = 0;
            for (int i = 0; i < HorrorEvents.Count; i++)
            {
                if (!Accept(i, channel, insanity, audio, visuals, ready, recent, since, avoidRecent)) continue;
                eligible[count] = i;
                count++;
            }
            return count;
        }

        static bool Accept(int id, int channel, float insanity, bool audio, bool visuals, bool[] ready, int[] recent, float[] since, bool avoidRecent)
        {
            if (id < 0 || id >= ready.Length || !ready[id]) return false;
            if (Channel(id) != channel) return false;
            if (insanity + 0.0000001f < MinInsanity(id)) return false;
            if (HorrorEvents.Visual(id)) { if (!visuals) return false; }
            else if (!audio) return false;
            if (since != null && id < since.Length && since[id] < Cooldown(id)) return false;
            if (since != null && (id == HorrorEvents.Knocking || id == HorrorEvents.MetalScrape))
            {
                int other = id == HorrorEvents.Knocking ? HorrorEvents.MetalScrape : HorrorEvents.Knocking;
                if (other < since.Length && since[other] < 60f) return false;
            }
            if (avoidRecent && recent != null)
            {
                for (int i = 0; i < recent.Length; i++) if (recent[i] == id) return false;
            }
            return true;
        }
    }

    public struct MoodSample
    {
        public float SampleTime;
        public int RoundGeneration;
        public bool Landed;
        public float FearRaw;
        public float FearNormalized;
        public HorrorScale.MoodStatus FearStatus;
        public float InsanityRaw;
        public float InsanityNormalized;
        public HorrorScale.MoodStatus InsanityStatus;
        public float Intensity;
        public int IntensityLevel;
        public bool ScaleVerified;
        public int NearbyPlayers;
        public int NearbyEnemies;
        public string Context;
        public bool FearValid;
        public bool InsanityValid;
        public int PlayerId;
        public bool LifeKnown;
        public bool RoundLanded;
        public bool PlayerAlive;
        public bool PlayerControlled;
        public bool Spectating;
        public bool ThreatActive;
        public bool Chased;
        public bool RecentDamage;
    }

    public struct MoodSeries
    {
        public int Valid;
        public int Invalid;
        public float Start;
        public float End;
        public float Min;
        public float Max;
        public float Sum;
        public float Rise;
        public float Decay;
        public float Previous;
        public bool Has;
        public bool HasPrevious;

        public void BreakChain() { HasPrevious = false; }

        public void Add(bool valid, float raw, bool continuous)
        {
            if (!valid) { Invalid++; HasPrevious = false; return; }
            if (!Has) { Start = raw; Min = raw; Max = raw; Has = true; }
            End = raw;
            if (raw < Min) Min = raw;
            if (raw > Max) Max = raw;
            Sum += raw;
            Valid++;
            if (HasPrevious && continuous)
            {
                float delta = raw - Previous;
                if (delta > 0f) Rise += delta;
                else Decay -= delta;
            }
            Previous = raw;
            HasPrevious = true;
        }

        public void ClearAggregates()
        {
            Valid = 0;
            Invalid = 0;
            Has = false;
            Sum = 0f;
            Rise = 0f;
            Decay = 0f;
        }
    }

    public sealed class MoodSampler
    {
        public const float Period = 1f;
        public const float Window = 15f;
        public MoodSeries Fear;
        public MoodSeries Insanity;
        public MoodSeries RoundFear;
        public MoodSeries RoundInsanity;
        public HorrorScale.MoodReading FearReading;
        public HorrorScale.MoodReading InsanityReading;
        public MoodSample Latest;
        public bool HasLatest;
        public int Expected;
        public int LastLevel = -2;
        public int RoundSeen = int.MinValue;
        public float WindowStart = -1f;
        public float LastSample = -100f;
        public long OriginMs = -1;
        public long LastSlot = -1;
        public long LastSampleMs = -1;
        public int Reads;
        public int OpenCaptured;
        public int OpenMissed;
        public int OpenValid;
        public int OpenFearValid;
        public int OpenInsanityValid;
        public int OpenIntensityValid;
        public int OpenBothValid;
        public string FearSourceKind = "vanilla_fear";
        public bool FearModPresent;
        public bool FearPatchReady;
        public string FearEffects = "unconfirmed";
        public bool FearPackagePresent;
        public bool FearMemberResolved;
        public bool FearPatchInstalled;
        public bool FearPatchObserved;
        public bool FearEffectConfigured;
        public bool FearEffectObserved;
        public long PublishedId;
        public long SegmentId;
        public long SegmentOriginMs = -1;
        public bool EmitLines = true;
        public int AccountedExpected;
        public int AccountedCaptured;
        public int AccountedMissed;
        public string LastRound = "";
        long openStartMs = -1;
        public string LastCoverage = "";
        public string LastGap = "";
        public float AllowedTime;
        public float BlockedTime;
        public int GateLanding, GateShip, GateAttack, GateDamage, GateCooldown, GateUnavailable, GateBelow, GateCandidate, GateStarted, GateAllowed;
        public string LastFearStatus = "";
        public string LastInsanityStatus = "";
        public HorrorScale.IntensityResult Gameplay;
        MoodSeries openFear;
        MoodSeries openInsanity;
        MoodSeries openIntensity;
        MoodSeries openFearNorm;
        MoodSeries openInsanityNorm;
        MoodSeries roundIntensity;
        long openPrevSlot = long.MinValue;
        long roundPrevSlot = long.MinValue;
        int roundPlayer = int.MinValue;
        bool roundWasLanded;
        string roundToken = "";
        long lastHoldMs = -1;
        int heldLevel = -2;
        string heldGate = "";
        bool heldLanded, heldOrbit, heldDead, heldInside, heldShip, heldBoth, heldFearOnly, heldInsanityOnly;
        bool heldAlone, heldThreat, heldChased, heldDamage;
        int heldNearbyPlayers, heldNearbyEnemies;
        int observedUnknownMs, aloneMs, threatMs, chasedMs, damageMs, gateBaseMs, cooldownMs, candidateMs, executorMs;
        long openLo = -1;
        long openHi = -1;
        long boundaryMs;
        int segmentGeneration = int.MinValue;
        int segmentPlayer = int.MinValue;
        bool segmentLanded;
        bool segmentAlive;
        bool segmentControlled;
        bool segmentSpectating;
        bool segmentStarted;
        bool segmentRoundSent;
        bool consent = true;
        bool consentKnown;
        bool emitRound;
        long closingId;
        int levelMs0, levelMs1, levelMs2, levelMs3, levelMs4, levelUnavailableMs, unknownMs;
        int landedMs, orbitMs, deadMs, insideMs, shipMs, bothMs, fearOnlyMs, insanityOnlyMs;
        string lastFearToken = "";

        public MoodSampler()
        {
            FearReading = HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.Unavailable);
            InsanityReading = HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.Unavailable);
            Gameplay = HorrorScale.IntensityResult.Unavailable();
        }

        public HorrorScale.IntensityResult SchedulerIntensity()
        {
            return HasLatest ? Gameplay : HorrorScale.IntensityResult.Unavailable();
        }

        public bool Due(float now) { return now - LastSample >= Period - 0.001f; }

        public void StartEpoch(long originMs)
        {
            OriginMs = originMs;
            LastSlot = -1;
            Reads = 0;
            OpenCaptured = 0;
            OpenMissed = 0;
            OpenValid = 0;
            WindowIndex = 0;
            LastCoverage = "";
            LastGap = "";
        }

        public long WindowIndex;
        public void SetConsent(bool report)
        {
            if (!consentKnown)
            {
                consent = report;
                consentKnown = true;
                return;
            }
            if (consent == report) return;
            if (!report)
            {
                DiscardDiagnostics();
                lastHoldMs = -1;
                heldLevel = -2;
                heldGate = "";
            }
            else BeginNextSegment(LastSampleMs < 0 ? 0 : LastSampleMs, true);
            consent = report;
        }

        public int NoteLife(long nowMs, bool roundLanded, bool alive, bool controlled, bool spectating, int generation, int playerId)
        {
            if (OriginMs < 0) return 0;
            boundaryMs = nowMs;
            ObserveClock(nowMs);
            MoodSample sample = new MoodSample();
            sample.LifeKnown = true;
            sample.RoundLanded = roundLanded;
            sample.PlayerAlive = alive;
            sample.PlayerControlled = controlled;
            sample.Spectating = spectating;
            sample.RoundGeneration = generation;
            sample.PlayerId = playerId;
            sample.Landed = roundLanded;
            return RefreshLife(sample, true, null, 0);
        }

        public int Service(long nowMs, bool allowed, MoodSample sample, bool haveSample, string[] lines, bool flush)
        {
            if (!allowed) return 0;
            if (OriginMs < 0) OriginMs = nowMs;
            boundaryMs = nowMs;
            long slot = (nowMs - OriginMs) / 1000;
            if (slot < 0) slot = 0;
            int count = 0;
            int emptyWindows = 0;
            if (!consent)
            {
                lastHoldMs = nowMs;
                heldLevel = -2;
                heldGate = "";
                if (slot > LastSlot) LastSlot = slot;
                if (!haveSample)
                {
                    HasLatest = false;
                    Gameplay = HorrorScale.IntensityResult.Unavailable();
                    return 0;
                }
                FearReading = sample.FearValid ? HorrorScale.MoodReading.FromRange(sample.FearRaw, 0f, 1f) : HorrorScale.MoodReading.Unknown(Absent(sample.FearStatus));
                InsanityReading = sample.InsanityValid ? HorrorScale.MoodReading.FromRange(sample.InsanityRaw, 0f, 100f) : HorrorScale.MoodReading.Unknown(Absent(sample.InsanityStatus));
                Gameplay = HorrorScale.IntensityResult.From(InsanityReading, FearReading);
                Latest = sample;
                HasLatest = true;
                return 0;
            }
            ObserveClock(nowMs);
            if (slot <= LastSlot)
            {
                if (!flush) return RefreshLife(sample, haveSample, lines, 0);
                if (OpenCaptured == 0 && OpenMissed == 0)
                {
                    if (segmentRoundSent) return 0;
                    return WriteRound(lines, 0);
                }
                emitRound = true;
                count = CloseWindow(lines, 0, ref emptyWindows, false);
                emitRound = false;
                BeginNextSegment(nowMs, true);
                Expected = 0;
                return count;
            }
            if (flush && !haveSample && OpenCaptured == 0 && OpenMissed == 0)
            {
                if (segmentRoundSent) return 0;
                LastSlot = slot;
                return WriteRound(lines, 0);
            }
            bool roundNow = haveSample && (sample.LifeKnown ? sample.RoundLanded : sample.Landed);
            bool aliveNow = haveSample && (sample.LifeKnown ? sample.PlayerAlive : sample.Landed);
            bool roundChanged = haveSample && segmentStarted && (sample.RoundGeneration != segmentGeneration || roundNow != segmentLanded || (!sample.LifeKnown && sample.PlayerId != segmentPlayer));
            bool playerChanged = haveSample && segmentStarted && sample.LifeKnown && !roundChanged && (sample.PlayerId != segmentPlayer || aliveNow != segmentAlive || sample.PlayerControlled != segmentControlled || sample.Spectating != segmentSpectating);
            bool flushUsed = false;
            if (roundChanged || playerChanged)
            {
                if (OpenCaptured > 0 || OpenMissed > 0)
                {
                    emitRound = roundChanged && segmentLanded;
                    count = CloseWindow(lines, count, ref emptyWindows, false);
                    emitRound = false;
                }
                else if (roundChanged && segmentLanded && !segmentRoundSent)
                    count = WriteRound(lines, count);
                BeginNextSegment(nowMs, roundChanged);
                if (playerChanged)
                {
                    RoundFear.BreakChain();
                    RoundInsanity.BreakChain();
                    roundIntensity.BreakChain();
                    roundPrevSlot = long.MinValue;
                    HasLatest = false;
                    Gameplay = HorrorScale.IntensityResult.Unavailable();
                }
                flushUsed = flush;
            }
            count = Account(slot, lines, count, ref emptyWindows);
            if (openHi >= 0 && slot >= openHi && (OpenCaptured > 0 || OpenMissed > 0))
                count = CloseWindow(lines, count, ref emptyWindows, true);
            EnsureWindow(slot);
            OpenCaptured++;
            if (haveSample && sample.FearValid) OpenFearValid++;
            if (haveSample && sample.InsanityValid) OpenInsanityValid++;
            if (haveSample && sample.Intensity >= 0f) OpenIntensityValid++;
            if (haveSample && sample.FearValid && sample.InsanityValid) OpenBothValid++;
            OpenValid = OpenBothValid;
            Reads++;
            LastSlot = slot;
            LastSampleMs = nowMs;
            LastSample = slot;
            int prior = LastLevel;
            Adopt(sample, haveSample, slot);
            if (EmitLines && haveSample) count = AppendStatus(sample, lines, count);
            if (EmitLines && haveSample && prior >= 0 && sample.IntensityLevel >= 0 && sample.IntensityLevel != prior)
                count = AppendLevels(prior, sample.IntensityLevel, lines, count);
            NoteLabels(sample, haveSample);
            if (haveSample)
            {
                segmentGeneration = sample.RoundGeneration;
                segmentLanded = sample.LifeKnown ? sample.RoundLanded : sample.Landed;
                segmentAlive = sample.LifeKnown ? sample.PlayerAlive : sample.Landed;
                segmentControlled = sample.PlayerControlled;
                segmentSpectating = sample.Spectating;
                segmentPlayer = sample.PlayerId;
                segmentStarted = true;
                if (SegmentOriginMs < 0) SegmentOriginMs = nowMs;
                if (segmentLanded) segmentRoundSent = false;
            }
            if (flush && !flushUsed)
            {
                emitRound = true;
                if (OpenCaptured > 0 || OpenMissed > 0)
                    count = CloseWindow(lines, count, ref emptyWindows, false);
                else if (!segmentRoundSent)
                    count = WriteRound(lines, count);
                emitRound = false;
                BeginNextSegment(nowMs, true);
            }
            Expected = OpenCaptured + OpenMissed;
            return count;
        }

        int Account(long slot, string[] lines, int count, ref int emptyWindows)
        {
            long next = LastSlot < 0 ? 0 : LastSlot + 1;
            if (next >= slot) return count;
            if (slot - next > 64)
            {
                if (openHi > 0 && (OpenCaptured > 0 || OpenMissed > 0))
                {
                    if (next < openHi)
                    {
                        AddMiss(openHi - next);
                        next = openHi;
                    }
                    count = CloseWindow(lines, count, ref emptyWindows, true);
                }
                long hi = (slot / 15) * 15;
                if (hi > next)
                {
                    count = EmitGap(lines, count, next, hi);
                    next = hi;
                }
                if (slot > next)
                {
                    EnsureWindow(next);
                    AddMiss(slot - next);
                }
                return count;
            }
            while (next < slot)
            {
                if (openHi >= 0 && next >= openHi && (OpenCaptured > 0 || OpenMissed > 0))
                    count = CloseWindow(lines, count, ref emptyWindows, true);
                EnsureWindow(next);
                AddMiss(1);
                next++;
            }
            return count;
        }

        void EnsureWindow(long slot)
        {
            if (openHi >= 0 && slot < openHi) return;
            openLo = slot;
            long grid = (slot / 15) * 15;
            openHi = grid + 15;
            WindowIndex = grid / 15;
            openStartMs = OriginMs + openLo * 1000;
        }

        void AddMiss(long slots)
        {
            if (slots <= 0) return;
            long next = (long)OpenMissed + slots;
            OpenMissed = next > int.MaxValue ? int.MaxValue : (int)next;
            unknownMs = Saturate(unknownMs, slots * 1000L);
        }

        int EmitGap(string[] lines, int count, long fromSlot, long toSlot)
        {
            long missed = toSlot - fromSlot;
            if (missed <= 0) return count;
            int missedCount = missed > int.MaxValue ? int.MaxValue : (int)missed;
            AccountedExpected += missedCount;
            AccountedMissed += missedCount;
            long start = OriginMs + fromSlot * 1000;
            long end = OriginMs + toSlot * 1000;
            string line = "CEGA outcome: Horror.SamplingGap op=horror-gap-" + fromSlot.ToString() + "-" + toSlot.ToString()
                + " stage=gap reason=suspend windowStartMs=" + start.ToString() + " windowEndMs=" + end.ToString()
                + " expectedSamples=" + missedCount.ToString() + " missed=" + missedCount.ToString() + " captured=0 windows=" + (missedCount / 15).ToString();
            LastGap = line;
            if (EmitLines && lines != null && count < lines.Length) lines[count++] = line;
            return count;
        }

        void BeginNextSegment(long nowMs, bool holdRound)
        {
            SegmentId++;
            SegmentOriginMs = nowMs;
            segmentStarted = false;
            segmentRoundSent = holdRound;
            openHi = -1;
            openLo = -1;
        }

        static int Saturate(int current, long add)
        {
            long sum = current + add;
            if (sum > 86400000L) return 86400000;
            if (sum < 0) return 0;
            return (int)sum;
        }

        void ObserveClock(long nowMs)
        {
            if (lastHoldMs < 0) { lastHoldMs = nowMs; return; }
            long delta = nowMs - lastHoldMs;
            if (delta < 0) delta = 0;
            lastHoldMs = nowMs;
            long known = delta > 2000L ? 2000L : delta;
            long stale = delta - known;
            if (stale > 0) observedUnknownMs = Saturate(observedUnknownMs, stale);
            if (known <= 0) return;
            if (heldLevel < -1) observedUnknownMs = Saturate(observedUnknownMs, known);
            else if (heldLevel < 0) levelUnavailableMs = Saturate(levelUnavailableMs, known);
            else if (heldLevel == 0) levelMs0 = Saturate(levelMs0, known);
            else if (heldLevel == 1) levelMs1 = Saturate(levelMs1, known);
            else if (heldLevel == 2) levelMs2 = Saturate(levelMs2, known);
            else if (heldLevel == 3) levelMs3 = Saturate(levelMs3, known);
            else levelMs4 = Saturate(levelMs4, known);
            if (heldLanded) landedMs = Saturate(landedMs, known);
            if (heldOrbit) orbitMs = Saturate(orbitMs, known);
            if (heldDead) deadMs = Saturate(deadMs, known);
            if (heldInside) insideMs = Saturate(insideMs, known);
            if (heldShip) shipMs = Saturate(shipMs, known);
            if (heldBoth) bothMs = Saturate(bothMs, known);
            else if (heldFearOnly) fearOnlyMs = Saturate(fearOnlyMs, known);
            else if (heldInsanityOnly) insanityOnlyMs = Saturate(insanityOnlyMs, known);
            if (heldAlone) aloneMs = Saturate(aloneMs, known);
            if (heldThreat) threatMs = Saturate(threatMs, known);
            if (heldChased) chasedMs = Saturate(chasedMs, known);
            if (heldDamage) damageMs = Saturate(damageMs, known);
            if (heldGate == "Allowed" || heldGate == "started") AllowedTime += known / 1000f;
            else if (heldGate.Length > 0) BlockedTime += known / 1000f;
            if (heldGate == "cooldown") cooldownMs = Saturate(cooldownMs, known);
            else if (heldGate == "no_candidate") candidateMs = Saturate(candidateMs, known);
            else if (heldGate == "executor_unavailable") executorMs = Saturate(executorMs, known);
            else if (heldGate == "LandingGrace" || heldGate == "landing_grace" || heldGate == "ShipBlocked" || heldGate == "on_ship" || heldGate == "UnderAttack" || heldGate == "under_attack" || heldGate == "RecentDamage" || heldGate == "recent_damage")
                gateBaseMs = Saturate(gateBaseMs, known);
        }

        void NoteLabels(MoodSample sample, bool haveSample)
        {
            int level = haveSample ? sample.IntensityLevel : -1;
            if (!haveSample || sample.Intensity < 0f) level = -1;
            heldLevel = level;
            heldLanded = haveSample && sample.Context != null && sample.Context.IndexOf("landed") >= 0;
            heldOrbit = haveSample && sample.Context != null && sample.Context.IndexOf("orbit") >= 0;
            heldDead = haveSample && sample.Context != null && sample.Context.IndexOf("dead") >= 0;
            heldInside = haveSample && sample.Context != null && sample.Context.IndexOf("inside") >= 0;
            heldShip = haveSample && sample.Context != null && sample.Context.IndexOf("ship") >= 0;
            heldBoth = haveSample && sample.FearValid && sample.InsanityValid;
            heldFearOnly = haveSample && sample.FearValid && !sample.InsanityValid;
            heldInsanityOnly = haveSample && sample.InsanityValid && !sample.FearValid;
            heldAlone = haveSample && sample.NearbyPlayers <= 0;
            heldThreat = haveSample && sample.ThreatActive;
            heldChased = haveSample && sample.Chased;
            heldDamage = haveSample && sample.RecentDamage;
            heldNearbyPlayers = haveSample ? sample.NearbyPlayers : 0;
            heldNearbyEnemies = haveSample ? sample.NearbyEnemies : 0;
        }

        int RefreshLife(MoodSample sample, bool haveSample, string[] lines, int count)
        {
            if (!haveSample || !segmentStarted) return count;
            bool roundNow = sample.LifeKnown ? sample.RoundLanded : sample.Landed;
            bool aliveNow = sample.LifeKnown ? sample.PlayerAlive : sample.Landed;
            bool roundChanged = sample.RoundGeneration != segmentGeneration || roundNow != segmentLanded || (!sample.LifeKnown && sample.PlayerId != segmentPlayer);
            bool playerChanged = sample.LifeKnown && !roundChanged && (sample.PlayerId != segmentPlayer || aliveNow != segmentAlive || sample.PlayerControlled != segmentControlled || sample.Spectating != segmentSpectating);
            if (!roundChanged && !playerChanged) return count;
            int emptyWindows = 0;
            if (OpenCaptured > 0 || OpenMissed > 0)
            {
                emitRound = roundChanged && segmentLanded;
                count = CloseWindow(lines, count, ref emptyWindows, false);
                emitRound = false;
            }
            else if (roundChanged && segmentLanded && !segmentRoundSent)
                count = WriteRound(lines, count);
            BeginNextSegment(boundaryMs, roundChanged);
            if (playerChanged)
            {
                RoundFear.BreakChain();
                RoundInsanity.BreakChain();
                roundIntensity.BreakChain();
                roundPrevSlot = long.MinValue;
                HasLatest = false;
                Gameplay = HorrorScale.IntensityResult.Unavailable();
            }
            segmentGeneration = sample.RoundGeneration;
            segmentLanded = roundNow;
            segmentAlive = aliveNow;
            segmentControlled = sample.PlayerControlled;
            segmentSpectating = sample.Spectating;
            segmentPlayer = sample.PlayerId;
            segmentStarted = true;
            return count;
        }

        void Adopt(MoodSample sample, bool haveSample, long slot)
        {
            if (!haveSample)
            {
                FearReading = HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.PackageMissing);
                InsanityReading = HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.PackageMissing);
                Gameplay = HorrorScale.IntensityResult.Unavailable();
                HasLatest = false;
                openPrevSlot = slot;
                return;
            }
            FearReading = sample.FearValid ? HorrorScale.MoodReading.FromRange(sample.FearRaw, 0f, 1f) : HorrorScale.MoodReading.Unknown(Absent(sample.FearStatus));
            InsanityReading = sample.InsanityValid ? HorrorScale.MoodReading.FromRange(sample.InsanityRaw, 0f, 100f) : HorrorScale.MoodReading.Unknown(Absent(sample.InsanityStatus));
            Gameplay = HorrorScale.IntensityResult.From(InsanityReading, FearReading);
            Latest = sample;
            HasLatest = true;
            string fearToken = sample.FearStatus.ToString();
            bool inRound = sample.LifeKnown ? sample.RoundLanded : sample.Landed;
            bool adjacent = openPrevSlot != long.MinValue && slot == openPrevSlot + 1;
            bool fearAdjacent = adjacent && (lastFearToken.Length == 0 || lastFearToken == fearToken);
            if (!inRound && segmentLanded) fearAdjacent = false;
            bool roundContinuous = roundPrevSlot != long.MinValue && slot == roundPrevSlot + 1 && sample.FearValid && sample.PlayerId == roundPlayer && fearToken == roundToken && inRound && roundWasLanded;
            openFear.Add(sample.FearValid, sample.FearRaw, fearAdjacent);
            Fear.Add(sample.FearValid, sample.FearRaw, fearAdjacent);
            openFearNorm.Add(sample.FearValid, sample.FearNormalized, fearAdjacent);
            openInsanity.Add(sample.InsanityValid, sample.InsanityRaw, adjacent && inRound == segmentLanded);
            Insanity.Add(sample.InsanityValid, sample.InsanityRaw, adjacent && inRound == segmentLanded);
            openInsanityNorm.Add(sample.InsanityValid, sample.InsanityNormalized, adjacent && inRound == segmentLanded);
            openIntensity.Add(sample.Intensity >= 0f, sample.Intensity < 0f ? 0f : sample.Intensity, adjacent && inRound == segmentLanded);
            if (!inRound || !sample.FearValid)
            {
                RoundFear.BreakChain();
                RoundInsanity.BreakChain();
                roundIntensity.BreakChain();
                roundPrevSlot = slot;
                roundWasLanded = inRound;
            }
            else if (sample.RoundGeneration > 0)
            {
                if (RoundSeen != sample.RoundGeneration)
                {
                    RoundFear = new MoodSeries();
                    RoundInsanity = new MoodSeries();
                    roundIntensity = new MoodSeries();
                    RoundSeen = sample.RoundGeneration;
                    roundContinuous = false;
                }
                RoundFear.Add(sample.FearValid, sample.FearRaw, roundContinuous);
                RoundInsanity.Add(sample.InsanityValid, sample.InsanityRaw, roundContinuous);
                roundIntensity.Add(sample.Intensity >= 0f, sample.Intensity < 0f ? 0f : sample.Intensity, roundContinuous);
                roundPrevSlot = slot;
                roundPlayer = sample.PlayerId;
                roundToken = fearToken;
                roundWasLanded = true;
            }
            lastFearToken = fearToken;
            openPrevSlot = slot;
            if (sample.IntensityLevel >= 0) LastLevel = sample.IntensityLevel;
        }

        void DiscardDiagnostics()
        {
            ResetOpen();
            RoundFear = new MoodSeries();
            RoundInsanity = new MoodSeries();
            roundIntensity = new MoodSeries();
            roundPrevSlot = long.MinValue;
            roundPlayer = int.MinValue;
            roundWasLanded = false;
            roundToken = "";
            segmentStarted = false;
            segmentRoundSent = true;
        }

        int WriteRound(string[] lines, int count)
        {
            string line = RoundLine();
            LastRound = line;
            segmentRoundSent = true;
            RoundFear = new MoodSeries();
            RoundInsanity = new MoodSeries();
            roundIntensity = new MoodSeries();
            if (EmitLines && lines != null && count < lines.Length) lines[count++] = line;
            return count;
        }

        static HorrorScale.MoodStatus Absent(HorrorScale.MoodStatus status)
        {
            if (status == HorrorScale.MoodStatus.Ready || status == HorrorScale.MoodStatus.Unavailable) return HorrorScale.MoodStatus.PackageMissing;
            return status;
        }

        void ResetOpen()
        {
            OpenCaptured = 0;
            OpenMissed = 0;
            OpenValid = 0;
            OpenFearValid = 0;
            OpenInsanityValid = 0;
            OpenIntensityValid = 0;
            OpenBothValid = 0;
            openStartMs = -1;
            openLo = -1;
            openHi = -1;
            GateLanding = GateShip = GateAttack = GateDamage = GateCooldown = 0;
            GateUnavailable = GateBelow = GateCandidate = GateStarted = GateAllowed = 0;
            AllowedTime = 0f;
            BlockedTime = 0f;
            levelMs0 = levelMs1 = levelMs2 = levelMs3 = levelMs4 = levelUnavailableMs = unknownMs = observedUnknownMs = 0;
            landedMs = orbitMs = deadMs = insideMs = shipMs = bothMs = fearOnlyMs = insanityOnlyMs = 0;
            aloneMs = threatMs = chasedMs = damageMs = gateBaseMs = cooldownMs = candidateMs = executorMs = 0;
            openFear.ClearAggregates();
            openFear.BreakChain();
            openInsanity.ClearAggregates();
            openInsanity.BreakChain();
            openIntensity.ClearAggregates();
            openIntensity.BreakChain();
            openFearNorm.ClearAggregates();
            openFearNorm.BreakChain();
            openInsanityNorm.ClearAggregates();
            openInsanityNorm.BreakChain();
            Fear.ClearAggregates();
            Fear.BreakChain();
            Insanity.ClearAggregates();
            Insanity.BreakChain();
            openPrevSlot = long.MinValue;
            lastFearToken = "";
        }

        int CloseWindow(string[] lines, int count, ref int emptyWindows, bool complete)
        {
            int captured = OpenCaptured;
            int missed = OpenMissed;
            int span = openHi > openLo ? (int)(openHi - openLo) : captured + missed;
            int expected = complete ? span : captured + missed;
            if (complete && captured + missed < expected) missed += expected - captured - missed;
            if (!complete && expected < captured + missed) expected = captured + missed;
            if (missed < 0) missed = 0;
            if (expected < 0) expected = 0;
            long id = PublishedId;
            PublishedId++;
            closingId = id;
            string line = CoverageLine(expected, captured, missed, complete, id);
            LastCoverage = line;
            AccountedExpected += expected;
            AccountedCaptured += captured;
            AccountedMissed += missed;
            if (captured == 0) emptyWindows++;
            if (EmitLines && !(captured == 0 && emptyWindows > 4) && lines != null && count < lines.Length) lines[count++] = line;
            if (EmitLines && lines != null && count < lines.Length) lines[count++] = GateLine();
            if (emitRound) count = WriteRound(lines, count);
            ResetOpen();
            return count;
        }

        string CoverageLine(int expected, int captured, int missed, bool complete, long id)
        {
            string sampling = expected == 0 ? "null" : HorrorScale.Num4(captured / (double)expected);
            string fearCoverage = captured == 0 ? "null" : HorrorScale.Num4(OpenFearValid / (double)captured);
            string insanityCoverage = captured == 0 ? "null" : HorrorScale.Num4(OpenInsanityValid / (double)captured);
            string total = expected == 0 ? "null" : HorrorScale.Num4(OpenBothValid / (double)expected);
            string fearTotal = expected == 0 ? "null" : HorrorScale.Num4(OpenFearValid / (double)expected);
            string insanityTotal = expected == 0 ? "null" : HorrorScale.Num4(OpenInsanityValid / (double)expected);
            string intensityCoverage = captured == 0 ? "null" : HorrorScale.Num4(OpenIntensityValid / (double)captured);
            long start = OriginMs + (openLo < 0 ? 0 : openLo) * 1000;
            long end = boundaryMs;
            if (complete && openHi >= 0) end = OriginMs + openHi * 1000;
            if (end < start) end = start;
            string line = "CEGA outcome: Horror.IntensityWindow op=horror-window-" + id.ToString() + " stage=aggregate reason=observed_context windowId=" + id.ToString()
                + " windowStartMs=" + start.ToString() + " windowEndMs=" + end.ToString()
                + " expectedSamples=" + expected.ToString() + " captured=" + captured.ToString() + " missed=" + missed.ToString()
                + " samplingCoverage=" + sampling + " sourceCoverage=" + fearCoverage + " fearCoverage=" + fearCoverage + " insanityCoverage=" + insanityCoverage + " totalCoverage=" + total
                + " fearValid=" + OpenFearValid.ToString() + " insanityValid=" + OpenInsanityValid.ToString()
                + " intensityValid=" + OpenIntensityValid.ToString() + " bothValid=" + OpenBothValid.ToString()
                + " fearStart=" + Point(openFear.Has, openFear.Start) + " fearEnd=" + Point(openFear.Has, openFear.End)
                + " fearMin=" + Point(openFear.Has, openFear.Min) + " fearMax=" + Point(openFear.Has, openFear.Max)
                + " fearMean=" + Mean(openFear) + " fearRise=" + Point(openFear.Has, openFear.Rise) + " fearDecay=" + Point(openFear.Has, openFear.Decay)
                + " insanityStart=" + Point(openInsanity.Has, openInsanity.Start) + " insanityEnd=" + Point(openInsanity.Has, openInsanity.End)
                + " insanityMean=" + Mean(openInsanity)
                + " intensityMean=" + Mean(openIntensity) + " intensityMax=" + Point(openIntensity.Has, openIntensity.Max);
            line += " bundle.fearNormStart=" + Fine(openFearNorm) + " bundle.fearNormEnd=" + FineEnd(openFearNorm) + " bundle.fearNormMin=" + FineMin(openFearNorm) + " bundle.fearNormMax=" + FineMax(openFearNorm)
                + " bundle.fearNormMean=" + FineMean(openFearNorm) + " bundle.fearNormRise=" + FineRise(openFearNorm) + " bundle.fearNormDecay=" + FineDecay(openFearNorm)
                + " bundle.insanityMin=" + Point(openInsanity.Has, openInsanity.Min) + " bundle.insanityMax=" + Point(openInsanity.Has, openInsanity.Max)
                + " bundle.insanityRise=" + Point(openInsanity.Has, openInsanity.Rise) + " bundle.insanityDecay=" + Point(openInsanity.Has, openInsanity.Decay)
                + " bundle.insanityNormStart=" + Fine(openInsanityNorm) + " bundle.insanityNormEnd=" + FineEnd(openInsanityNorm) + " bundle.insanityNormMin=" + FineMin(openInsanityNorm) + " bundle.insanityNormMax=" + FineMax(openInsanityNorm)
                + " bundle.insanityNormMean=" + FineMean(openInsanityNorm) + " bundle.insanityNormRise=" + FineRise(openInsanityNorm) + " bundle.insanityNormDecay=" + FineDecay(openInsanityNorm)
                + " bundle.fearTotalCoverage=" + fearTotal + " bundle.insanityTotalCoverage=" + insanityTotal + " bundle.intensityCoverage=" + intensityCoverage;
            line += " clock.segmentId=" + SegmentId.ToString() + " clock.roundGeneration=" + (segmentGeneration < 0 ? 0 : segmentGeneration).ToString()
                + " clock.level0Ms=" + levelMs0.ToString() + " clock.level1Ms=" + levelMs1.ToString() + " clock.level2Ms=" + levelMs2.ToString() + " clock.level3Ms=" + levelMs3.ToString() + " clock.level4Ms=" + levelMs4.ToString()
                + " clock.levelUnavailableMs=" + levelUnavailableMs.ToString() + " clock.unknownMs=" + unknownMs.ToString() + " clock.observedUnknownMs=" + observedUnknownMs.ToString()
                + " clock.landedMs=" + landedMs.ToString() + " clock.orbitMs=" + orbitMs.ToString() + " clock.deadMs=" + deadMs.ToString()
                + " clock.insideMs=" + insideMs.ToString() + " clock.shipMs=" + shipMs.ToString()
                + " clock.bothMs=" + bothMs.ToString() + " clock.fearOnlyMs=" + fearOnlyMs.ToString() + " clock.insanityOnlyMs=" + insanityOnlyMs.ToString()
                + " clock.aloneMs=" + aloneMs.ToString() + " clock.threatMs=" + threatMs.ToString() + " clock.chasedMs=" + chasedMs.ToString() + " clock.damageMs=" + damageMs.ToString()
                + " clock.nearbyPlayers=" + heldNearbyPlayers.ToString() + " clock.nearbyEnemies=" + heldNearbyEnemies.ToString()
                + " clock.gateBaseMs=" + gateBaseMs.ToString() + " clock.cooldownMs=" + cooldownMs.ToString() + " clock.candidateMs=" + candidateMs.ToString() + " clock.executorMs=" + executorMs.ToString()
                + " clock.allowedMs=" + ((int)Math.Round(AllowedTime * 1000f)).ToString() + " clock.blockedMs=" + ((int)Math.Round(BlockedTime * 1000f)).ToString();
            return line;
        }

        static string Fine(MoodSeries series) { return series.Has ? HorrorScale.Num5(series.Start) : "null"; }
        static string FineEnd(MoodSeries series) { return series.Has ? HorrorScale.Num5(series.End) : "null"; }
        static string FineMin(MoodSeries series) { return series.Has ? HorrorScale.Num5(series.Min) : "null"; }
        static string FineMax(MoodSeries series) { return series.Has ? HorrorScale.Num5(series.Max) : "null"; }
        static string FineRise(MoodSeries series) { return series.Has ? HorrorScale.Num5(series.Rise) : "null"; }
        static string FineDecay(MoodSeries series) { return series.Has ? HorrorScale.Num5(series.Decay) : "null"; }
        static string FineMean(MoodSeries series)
        {
            if (!series.Has || series.Valid <= 0) return "null";
            return HorrorScale.Num5(series.Sum / series.Valid);
        }

        static string Mean(MoodSeries series)
        {
            if (!series.Has || series.Valid <= 0) return "null";
            return Point(true, series.Sum / series.Valid);
        }

        static string Point(bool has, float value)
        {
            if (!has || float.IsNaN(value) || float.IsInfinity(value)) return "null";
            return HorrorScale.Num(value);
        }


        public static bool ShouldRead(bool horrorOn, bool report) { return horrorOn || report; }

        public int Push(MoodSample sample, float now, bool flush, bool report, string[] lines)
        {
            EmitLines = report;
            long ms = (long)Math.Round(now * 1000d);
            return Service(ms, true, sample, true, lines, flush);
        }

        public void AddGate(string reason, float seconds)
        {
            heldGate = reason ?? "";
            if (reason == "no_candidate") { GateCandidate++; return; }
            if (reason == "LandingGrace" || reason == "landing_grace") GateLanding++;
            else if (reason == "ShipBlocked" || reason == "on_ship") GateShip++;
            else if (reason == "UnderAttack" || reason == "under_attack") GateAttack++;
            else if (reason == "RecentDamage" || reason == "recent_damage") GateDamage++;
            else if (reason == "cooldown") GateCooldown++;
            else if (reason == "source_unavailable") GateUnavailable++;
            else if (reason == "below_threshold") GateBelow++;
            else if (reason == "no_candidate") GateCandidate++;
            else if (reason == "started") GateStarted++;
            else if (reason == "Allowed") GateAllowed++;
        }

        int AppendStatus(MoodSample sample, string[] lines, int count)
        {
            if (lines == null) return count;
            string fearStatus = sample.FearStatus.ToString();
            string insanityStatus = sample.InsanityStatus.ToString();
            if (fearStatus != LastFearStatus && count < lines.Length)
            {
                LastFearStatus = fearStatus;
                lines[count++] = HorrorScale.FearLine(FearReading, FearSourceKind, FearModPresent, FearPatchInstalled, FearEffectObserved ? FearEffects : "unconfirmed")
                    + " package=" + (FearPackagePresent ? "present" : "absent")
                    + " memberResolved=" + (FearMemberResolved ? "true" : "false")
                    + " patchInstalled=" + (FearPatchInstalled ? "true" : "false")
                    + " patchObserved=" + (FearPatchObserved ? "true" : "false")
                    + " effectConfigured=" + (FearEffectConfigured ? "true" : "false")
                    + " effectObserved=" + (FearEffectObserved ? "true" : "false")
                    + " attribution=observed_context";
            }
            if (insanityStatus != LastInsanityStatus && count < lines.Length)
            {
                LastInsanityStatus = insanityStatus;
                lines[count++] = HorrorScale.InsanityLine(InsanityReading);
            }
            return count;
        }

        static int AppendLevels(int from, int to, string[] lines, int count)
        {
            if (lines == null) return count;
            int step = to > from ? 1 : -1;
            for (int level = from; level != to; level += step)
            {
                if (count >= lines.Length) return count;
                int next = level + step;
                lines[count++] = "CEGA outcome: Horror.LevelChanged op=horror-level stage=" + next.ToString() + " reason=threshold level=" + next.ToString() + " from=" + level.ToString();
            }
            return count;
        }

        string WindowLine(string context)
        {
            string line = "CEGA outcome: Horror.IntensityWindow op=horror-window stage=window reason=observed_context attribution=observed_context sampleCount=" + Expected.ToString() + " expectedSamples=" + Expected.ToString();
            line += SeriesText("fear", Fear, Expected);
            line += SeriesText("insanity", Insanity, Expected);
            if (!string.IsNullOrEmpty(context)) line += " context=" + context;
            return line;
        }

        static string SeriesText(string name, MoodSeries series, int expected)
        {
            string text = " " + name + "Valid=" + series.Valid.ToString();
            if (!series.Has || expected <= 0) return text;
            text += " " + name + "Start=" + HorrorScale.Num(series.Start);
            text += " " + name + "End=" + HorrorScale.Num(series.End);
            text += " " + name + "Min=" + HorrorScale.Num(series.Min);
            text += " " + name + "Max=" + HorrorScale.Num(series.Max);
            text += " " + name + "Mean=" + HorrorScale.Num(series.Sum / series.Valid);
            text += " " + name + "Rise=" + HorrorScale.Num(series.Rise);
            text += " " + name + "Decay=" + HorrorScale.Num(series.Decay);
            text += " " + name + "Coverage=" + HorrorScale.Num(series.Valid / (float)expected);
            return text;
        }

        string GateLine()
        {
            int allowedMs = (int)Math.Round(AllowedTime * 1000f);
            int blockedMs = (int)Math.Round(BlockedTime * 1000f);
            if (allowedMs < 0) allowedMs = 0;
            if (blockedMs < 0) blockedMs = 0;
            return "CEGA outcome: Horror.GateWindow op=horror-gate-" + closingId.ToString() + " stage=window reason=observed_context windowId=" + closingId.ToString()
                + " landingGrace=" + GateLanding.ToString()
                + " onShip=" + GateShip.ToString() + " underAttack=" + GateAttack.ToString() + " recentDamage=" + GateDamage.ToString()
                + " cooldown=" + GateCooldown.ToString() + " sourceUnavailable=" + GateUnavailable.ToString() + " belowThreshold=" + GateBelow.ToString()
                + " noCandidate=" + GateCandidate.ToString() + " started=" + GateStarted.ToString() + " allowed=" + GateAllowed.ToString()
                + " allowedMs=" + allowedMs.ToString() + " blockedMs=" + blockedMs.ToString();
        }

        string RoundLine()
        {
            int generation = segmentGeneration < 0 ? 0 : segmentGeneration;
            string line = "CEGA outcome: Horror.RoundSummary op=horror-round-" + SegmentId.ToString() + "-" + PublishedId.ToString() + " stage=ended reason=observed_context attribution=observed_context segmentId=" + SegmentId.ToString() + " roundGeneration=" + generation.ToString();
            line += RoundSeries("fear", RoundFear);
            line += RoundSeries("insanity", RoundInsanity);
            line += RoundSeries("intensity", roundIntensity);
            return line;
        }

        static string RoundSeries(string name, MoodSeries series)
        {
            string text = " " + name + "Valid=" + series.Valid.ToString();
            if (!series.Has || series.Valid <= 0)
                return text + " " + name + "Start=null " + name + "End=null " + name + "Min=null " + name + "Max=null " + name + "Mean=null " + name + "Rise=null " + name + "Decay=null";
            text += " " + name + "Start=" + HorrorScale.Num(series.Start);
            text += " " + name + "End=" + HorrorScale.Num(series.End);
            text += " " + name + "Min=" + HorrorScale.Num(series.Min);
            text += " " + name + "Max=" + HorrorScale.Num(series.Max);
            text += " " + name + "Mean=" + HorrorScale.Num(series.Sum / series.Valid);
            text += " " + name + "Rise=" + HorrorScale.Num(series.Rise);
            text += " " + name + "Decay=" + HorrorScale.Num(series.Decay);
            return text;
        }

        void ClearWindow()
        {
            Fear.ClearAggregates();
            Insanity.ClearAggregates();
            Expected = 0;
            AllowedTime = 0f;
            BlockedTime = 0f;
            GateLanding = GateShip = GateAttack = GateDamage = GateCooldown = 0;
            GateUnavailable = GateBelow = GateCandidate = GateStarted = GateAllowed = 0;
        }

        void ClearRound()
        {
            RoundFear = new MoodSeries();
            RoundInsanity = new MoodSeries();
            LastLevel = -2;
        }
    }

    public struct HorrorMoment
    {
        public bool Loading;
        public bool Spectating;
        public bool Menu;
        public bool Cutscene;
        public bool Landed;
        public bool OnShip;
        public bool ShipAllowed;
        public bool UnderAttack;
        public bool Dead;
        public bool RoundActive;
        public float SinceLanding;
        public float SinceDamage;
    }

    public enum HorrorGateReason
    {
        Allowed, Loading, Spectating, Menu, Cutscene, Dead, NoRound, NotLanded, LandingGrace,
        ShipBlocked, UnderAttack, RecentDamage, NoIntensity
    }

    public static class HorrorGates
    {
        public static bool Allow(HorrorMoment moment) { return Evaluate(moment) == HorrorGateReason.Allowed; }

        public static HorrorGateReason Evaluate(HorrorMoment moment)
        {
            if (moment.Loading) return HorrorGateReason.Loading;
            if (moment.Spectating) return HorrorGateReason.Spectating;
            if (moment.Menu) return HorrorGateReason.Menu;
            if (moment.Cutscene) return HorrorGateReason.Cutscene;
            if (moment.Dead) return HorrorGateReason.Dead;
            if (!moment.RoundActive) return HorrorGateReason.NoRound;
            if (!moment.Landed) return HorrorGateReason.NotLanded;
            if (moment.SinceLanding < 60f) return HorrorGateReason.LandingGrace;
            if (moment.OnShip && !moment.ShipAllowed) return HorrorGateReason.ShipBlocked;
            if (moment.UnderAttack) return HorrorGateReason.UnderAttack;
            if (moment.SinceDamage >= 0f && moment.SinceDamage < 10f) return HorrorGateReason.RecentDamage;
            return HorrorGateReason.Allowed;
        }
    }

    public static class HorrorEvents
    {
        public const int Footsteps = 0;
        public const int Run = 1;
        public const int Door = 2;
        public const int Meow = 3;
        public const int Drop = 4;
        public const int Flash = 5;
        public const int Radio = 6;
        public const int Ladder = 7;
        public const int Crowbar = 8;
        public const int Breath = 9;
        public const int Shadow = 10;
        public const int Silhouette = 11;
        public const int Monster = 12;
        public const int Item = 13;
        public const int Employee = 14;
        public const int Vanish = 15;
        public const int GirlLaugh = 16;
        public const int PossessedLaugh = 17;
        public const int Crying = 18;
        public const int Knocking = 19;
        public const int MetalScrape = 20;
        public const int Count = 21;

        static readonly float[] minimum = new float[]
        {
            0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f,
            0.40f, 0.40f, 0.60f, 0.60f, 0.70f, 0.80f, 0.45f, 0.80f, 0.60f, 0.35f, 0.50f
        };
        static readonly bool[] visual = new bool[]
        {
            false, false, false, false, false, false, false, false, false, false,
            true, true, true, true, true, true, false, false, false, false, false
        };
        static readonly float[] lifeMin = new float[]
        {
            0.4f, 0.6f, 0.5f, 0.4f, 0.3f, 0.2f, 0.4f, 0.5f, 0.4f, 0.8f,
            0.3f, 0.5f, 0.8f, 2f, 2f, 0.2f, 2f, 2f, 3f, 1f, 2f
        };
        static readonly float[] lifeMax = new float[]
        {
            0.8f, 1.2f, 0.9f, 0.8f, 0.6f, 0.4f, 0.8f, 0.9f, 0.7f, 1.4f,
            0.8f, 1.5f, 2.5f, 5f, 5f, 1f, 3f, 3f, 4f, 2f, 3f
        };

        public static bool Visual(int id)
        {
            return id >= 0 && id < Count && visual[id];
        }

        public static bool Allows(float intensity, int id, bool audio, bool visuals)
        {
            if (id < 0 || id >= Count || intensity < minimum[id]) return false;
            if (visual[id]) return visuals;
            return audio;
        }

        public static int Pick(float intensity, int roll, bool audio, bool visuals, int[] eligible)
        {
            if (eligible == null || eligible.Length < Count) return -1;
            int count = 0;
            for (int i = 0; i < Count; i++)
            {
                if (!Allows(intensity, i, audio, visuals)) continue;
                eligible[count] = i;
                count++;
            }
            if (count == 0) return -1;
            int index = roll % count;
            if (index < 0) index += count;
            return eligible[index];
        }

        public static int PickReady(float intensity, int roll, bool audio, bool visuals, int[] eligible, bool[] ready)
        {
            if (eligible == null || eligible.Length < Count || ready == null || ready.Length < Count) return -1;
            int count = 0;
            for (int i = 0; i < Count; i++)
            {
                if (!ready[i] || !Allows(intensity, i, audio, visuals)) continue;
                eligible[count] = i;
                count++;
            }
            if (count == 0) return -1;
            int index = roll % count;
            if (index < 0) index += count;
            return eligible[index];
        }

        public static string EffectName(int id)
        {
            if (id == Footsteps) return "Footsteps";
            if (id == Run) return "Run";
            if (id == Door) return "Door";
            if (id == Meow) return "Meow";
            if (id == Drop) return "Drop";
            if (id == Flash) return "Flash";
            if (id == Radio) return "Radio";
            if (id == Ladder) return "Ladder";
            if (id == Crowbar) return "Crowbar";
            if (id == Breath) return "Breath";
            if (id == GirlLaugh) return "GirlLaugh";
            if (id == PossessedLaugh) return "PossessedLaugh";
            if (id == Crying) return "Crying";
            if (id == Knocking) return "Knocking";
            if (id == MetalScrape) return "MetalScrape";
            return "Visual";
        }

        public static string SourceKind(int id)
        {
            if (id == Footsteps || id == Run) return "footsteps";
            if (id == Door) return "door";
            if (id == Meow) return "meow";
            if (id == Drop) return "item_drop";
            if (id == Flash) return "flashlight";
            if (id == Radio) return "radio";
            if (id == Ladder) return "ladder";
            if (id == Crowbar) return "tool_hit";
            if (id == Breath) return "breath";
            if (id >= GirlLaugh && id < Count) return "recorded_audio";
            return "render_copy";
        }

        public static string AudioName(int id)
        {
            if (id == Footsteps) return "footstep";
            if (id == Run) return "run";
            if (id == Door) return "door";
            if (id == Meow) return "meow";
            if (id == Drop) return "drop";
            if (id == Flash) return "flash";
            if (id == Radio) return "radio";
            if (id == Ladder) return "ladder";
            if (id == Crowbar) return "crowbar";
            if (id == Breath) return "breath";
            if (id >= GirlLaugh && id < Count) return EffectName(id);
            return "audio";
        }

        public static int StepIndex(int id, int surface, int length)
        {
            if (length < 1) return -1;
            if (surface < 0) surface = 0;
            int walk = surface % length;
            if (id == Footsteps) return walk;
            if (id != Run) return -1;
            if (length < 2) return -1;
            return (walk + 1) % length;
        }

        public static int SequenceCount(int id)
        {
            if (id == Run) return 5;
            if (id == Footsteps) return 4;
            return 1;
        }

        public static float SequenceGap(int id)
        {
            if (id == Run) return 0.28f;
            if (id == Footsteps) return 0.6f;
            return 0f;
        }

        public static int PrivateLayer(int localMask, int otherMask)
        {
            for (int layer = 16; layer < 32; layer++)
            {
                int bit = 1 << layer;
                if ((localMask & bit) == 0) continue;
                if ((otherMask & bit) != 0) continue;
                return layer;
            }
            return -1;
        }

        public static bool ResourceReady(bool mesh, bool renderer, bool material)
        {
            return mesh && renderer && material;
        }

        public static string MoodRead(bool member, bool instance, bool finite)
        {
            if (!member) return "member_missing";
            if (!instance) return "instance_waiting";
            if (!finite) return "invalid_value";
            return "ready";
        }

        public static float FailureWait(int failures)
        {
            if (failures <= 1) return 3f;
            if (failures == 2) return 6f;
            return 10f;
        }

        public static float Life(int id, int roll)
        {
            if (id < 0 || id >= Count) return 0f;
            float span = lifeMax[id] - lifeMin[id];
            int unit = roll % 1024;
            if (unit < 0) unit += 1024;
            return lifeMin[id] + span * (unit / 1023f);
        }

        public static float Gap(int level)
        {
            if (level <= 1) return 45f;
            if (level == 2) return 25f;
            if (level == 3) return 15f;
            return 8f;
        }
    }

    public static class FootstepCatalog
    {
        public const string Owner = "StartOfRound";
        public const string CatalogMember = "footstepSurfaces";
        public const string ClipMember = "clips";
        public const string IndexMember = "currentFootstepSurfaceIndex";
        public const string AbsentMember = "footstepSFX";

        public static string Classify(bool roundPresent, bool memberPresent, bool typeMatches, bool threw, int surfaces, int validClips)
        {
            if (!roundPresent) return "round_unavailable";
            if (!memberPresent) return "member_missing";
            if (!typeMatches) return "type_mismatch";
            if (threw) return "read_failed";
            if (surfaces < 0) return "catalog_missing";
            if (surfaces == 0) return "catalog_empty";
            if (validClips <= 0) return "clips_empty";
            return "ready";
        }

        public static bool Usable(string reason)
        {
            return reason == "ready";
        }

        public static int Vary(int clipCount, int pulse, int roll)
        {
            if (clipCount < 1) return -1;
            if (clipCount == 1) return 0;
            int spin = roll < 0 ? 0 : roll % clipCount;
            int index = pulse + spin;
            if (index < 0) index = 0;
            return index % clipCount;
        }

        public static int ProbeDelay(int attempt)
        {
            if (attempt <= 1) return 2;
            if (attempt == 2) return 5;
            return 15;
        }

        public static string ClassifyDetail(bool roundPresent, bool memberPresent, bool typeMatches, bool threw, int surfaces, int validClips, bool clipsMissing, bool destroyedOnly)
        {
            if (destroyedOnly && validClips <= 0) return "resource_destroyed";
            if (clipsMissing) return "clips_missing";
            if (surfaces > 0 && validClips < 0) return "surface_invalid";
            return Classify(roundPresent, memberPresent, typeMatches, threw, surfaces, validClips);
        }
    }

    public static class AssetAvailability
    {
        public static string Category(string name, bool clipFound)
        {
            if (clipFound) return "ready";
            if (name == "GirlLaugh" || name == "Whisper" || name == "Crying" || name == "PhantomVoice" || name == "GirlVisual") return "resource_unavailable";
            return "clips_missing";
        }
    }

    public static class SequencePlan
    {
        public static string Start(string name, bool resourceReady, float insanity)
        {
            if (float.IsNaN(insanity) || insanity < 0.90f) return "below_threshold";
            if (name == "S01") return resourceReady ? "footsteps" : "resource_unavailable";
            if (name == "S02" || name == "S03") return "resource_unavailable";
            return "unknown";
        }
    }

    public sealed class CrewSequencePlan
    {
        public int Phase { get; private set; }
        public float Due { get; private set; }
        public float Deadline { get; private set; }
        public bool Active { get { return Phase != 0; } }

        public void Begin(float now)
        {
            Phase = 1;
            Due = now + 3.3f;
            Deadline = Due + 3f;
        }

        public bool Ready(float now) { return Active && now >= Due && now <= Deadline; }
        public bool Expired(float now) { return Active && now > Deadline; }

        public void VoicePlayed(float now, float length)
        {
            if (Phase != 1) return;
            Phase = 2;
            Due = now + Math.Max(1.5f, Math.Min(6f, length)) + 2.5f;
            Deadline = Due + 3f;
        }

        public void Clear() { Phase = 0; Due = Deadline = 0f; }
    }

    public sealed class StepSeries
    {
        public int Effect = -1;
        public int Planned;
        public int Actual;
        public int Generation;
        public int Slot = -1;
        public float NextAt;
        public bool Open;
        public string Outcome = "";

        public bool Begin(int effect, int generation, int slot, bool sourceReady, bool clipReady, float now)
        {
            if (Open) return false;
            Effect = effect;
            Generation = generation;
            Slot = slot;
            Planned = HorrorEvents.SequenceCount(effect);
            if (Planned < 1) Planned = 1;
            Actual = 0;
            NextAt = now;
            if (!sourceReady || !clipReady)
            {
                Open = false;
                Outcome = "rejected";
                return false;
            }
            Open = true;
            Outcome = "playing";
            return true;
        }

        public string Gate(float now, int generation, bool alive, bool sourceReady, bool clipReady)
        {
            if (!Open) return Outcome;
            if (generation != Generation || !alive)
            {
                Open = false;
                Outcome = "cancelled";
                return Outcome;
            }
            if (now + 0.001f < NextAt) return "waiting";
            if (!sourceReady || !clipReady)
            {
                Open = false;
                Outcome = "failed";
                return Outcome;
            }
            return "due";
        }

        public string NotePlayback(bool played, float now)
        {
            if (!Open) return Outcome;
            if (!played)
            {
                Open = false;
                Outcome = "failed";
                return Outcome;
            }
            return Commit(now);
        }

        public string Expire(float now, float deadline)
        {
            if (!Open) return Outcome;
            if (deadline > 0f && now > deadline)
            {
                Open = false;
                Outcome = "expired";
                return Outcome;
            }
            return "playing";
        }

        public string Commit(float now)
        {
            if (!Open) return Outcome;
            Actual++;
            if (Actual >= Planned)
            {
                Open = false;
                Outcome = "sequence_submitted";
                return Outcome;
            }
            NextAt = now + HorrorEvents.SequenceGap(Effect);
            return "playing";
        }
    }

    public struct VisibilityPlan
    {
        public int Layer;
        public bool Borrow;
    }

    public static class HorrorVisibility
    {
        public static VisibilityPlan Plan(int localMask, int[] others)
        {
            VisibilityPlan plan = new VisibilityPlan();
            plan.Layer = -1;
            int exclusive = -1;
            int free = -1;
            for (int layer = 16; layer < 32; layer++)
            {
                int bit = 1 << layer;
                bool local = (localMask & bit) != 0;
                bool other = false;
                if (others != null)
                {
                    for (int i = 0; i < others.Length; i++) if ((others[i] & bit) != 0) other = true;
                }
                if (local && !other && exclusive < 0) exclusive = layer;
                else if (!local && !other && free < 0) free = layer;
            }
            if (exclusive >= 0) plan.Layer = exclusive;
            else if (free >= 0) { plan.Layer = free; plan.Borrow = true; }
            return plan;
        }

        public static int RestoreBit(int currentMask, int addedBit)
        {
            if (addedBit == 0) return currentMask;
            return currentMask & ~addedBit;
        }
    }

    public sealed class AudioLeaseBook
    {
        public int[] Owner;
        public int[] Generation;
        public int[] Planned;
        public int[] Actual;
        public bool[] Shared;
        public string[] State;
        public float[] Deadline;

        public AudioLeaseBook(int count)
        {
            Owner = new int[count];
            Generation = new int[count];
            Planned = new int[count];
            Actual = new int[count];
            Shared = new bool[count];
            State = new string[count];
            Deadline = new float[count];
        }

        public int FreeCount()
        {
            int count = 0;
            for (int i = 0; i < Owner.Length; i++) if (!Held(i)) count++;
            return count;
        }

        public bool Held(int slot)
        {
            return slot >= 0 && slot < Owner.Length && Owner[slot] != 0 && State[slot] == "running";
        }

        public bool Reserve(int slot, int op, int generation, int planned, bool shared)
        {
            if (Held(slot)) return false;
            if (slot < 0 || slot >= Owner.Length) return false;
            Owner[slot] = op;
            Generation[slot] = generation;
            Planned[slot] = planned;
            Actual[slot] = 0;
            Shared[slot] = shared;
            State[slot] = "running";
            Deadline[slot] = 0f;
            return true;
        }

        public bool NotePlay(int slot, int generation)
        {
            if (!Held(slot) || Generation[slot] != generation) return false;
            if (Actual[slot] >= Planned[slot]) return false;
            Actual[slot]++;
            return true;
        }

        public bool Pulse(int slot, int generation)
        {
            return NotePlay(slot, generation);
        }

        public bool ReleaseIfDone(int slot, bool soundPlaying)
        {
            if (!Held(slot) || soundPlaying || Actual[slot] < Planned[slot]) return false;
            State[slot] = "done";
            Owner[slot] = 0;
            return true;
        }

        public void Arm(int slot, float deadline)
        {
            if (Held(slot)) Deadline[slot] = deadline;
        }

        public struct ServiceResult
        {
            public int Completed;
            public int Expired;
            public int Cancelled;
            public int Held;
            public int Free;
            public int Planned;
            public int Actual;
        }

        public ServiceResult Service(float now, bool[] playing, bool[] present)
        {
            ServiceResult result = new ServiceResult();
            result.Expired = Expire(now);
            for (int i = 0; i < Owner.Length; i++)
            {
                if (!Held(i)) continue;
                result.Planned += Planned[i];
                result.Actual += Actual[i];
                if (present != null && i < present.Length && !present[i])
                {
                    State[i] = "cancelled";
                    Owner[i] = 0;
                    result.Cancelled++;
                    continue;
                }
                bool sound = playing != null && i < playing.Length && playing[i];
                if (ReleaseIfDone(i, sound)) result.Completed++;
            }
            result.Free = FreeCount();
            result.Held = Owner.Length - result.Free;
            return result;
        }

        public int CancelShared()
        {
            int count = 0;
            for (int i = 0; i < Owner.Length; i++)
            {
                if (!Held(i) || !Shared[i]) continue;
                State[i] = "cancelled";
                Owner[i] = 0;
                count++;
            }
            return count;
        }

        public int Expire(float now)
        {
            int count = 0;
            for (int i = 0; i < Owner.Length; i++)
            {
                if (!Held(i) || Deadline[i] <= 0f || now <= Deadline[i]) continue;
                State[i] = "expired";
                Owner[i] = 0;
                count++;
            }
            return count;
        }

        public int CancelStale(int generation)
        {
            int count = 0;
            for (int i = 0; i < Owner.Length; i++)
            {
                if (!Held(i) || Generation[i] == generation) continue;
                State[i] = "cancelled";
                Owner[i] = 0;
                Deadline[i] = 0f;
                count++;
            }
            return count;
        }

        public bool ReleaseIdle(int slot)
        {
            return ReleaseIdle(slot, Generation[slot]);
        }

        public bool ReleaseIdle(int slot, int generation)
        {
            if (slot < 0 || slot >= Owner.Length || !Held(slot) || Generation[slot] != generation) return false;
            State[slot] = "abandoned";
            Owner[slot] = 0;
            Deadline[slot] = 0f;
            return true;
        }

        public int Cancel(bool includeShared)
        {
            int count = 0;
            for (int i = 0; i < Owner.Length; i++)
            {
                if (!Held(i) || (!includeShared && Shared[i])) continue;
                State[i] = "cancelled";
                Owner[i] = 0;
                count++;
            }
            return count;
        }
    }

    public sealed class MoodBind
    {
        public string Phase = "unresolved";
        public int Waits;

        public bool Tick(bool memberFound, bool instanceFound, bool finite)
        {
            if (!memberFound)
            {
                Phase = "member_missing";
                return false;
            }
            if (!instanceFound)
            {
                Phase = "instance_waiting";
                Waits++;
                return false;
            }
            if (!finite)
            {
                Phase = "invalid_value";
                return false;
            }
            Phase = "ready";
            return true;
        }
    }

    public static class PhantomRules
    {
        public const bool CanAttack = false;

        public static bool Legal(bool networkObject, bool collider, bool enemyAi, bool grabbable, bool agent, bool damage, bool scan)
        {
            return !networkObject && !collider && !enemyAi && !grabbable && !agent && !damage && !scan;
        }

        public static bool InFrame(float x, float y, float depth)
        {
            return depth > 0f && x > 0.08f && x < 0.92f && y > 0.08f && y < 0.92f;
        }

        public static bool ItemGone(float distance, float age, float life)
        {
            if (age >= life) return true;
            return distance <= 2f;
        }
    }
    public static class InsanityGrowth
    {
        public static float Scale(float amount, float multiplier)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return amount;
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 1f || multiplier > 2f) return amount;
            float scaled = amount * multiplier;
            return float.IsInfinity(scaled) ? amount : scaled;
        }
    }
}
