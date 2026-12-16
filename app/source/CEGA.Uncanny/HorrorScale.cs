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
            string status = reading.Status.ToString();
            if (string.IsNullOrEmpty(sourceKind)) sourceKind = "vanilla_fear";
            string line = "CEGA outcome: Fear.SourceStatus op=fear-read stage=" + status + " reason=" + status + " sourceKind=" + sourceKind + " fearMod=" + (modPresent ? "present" : "absent") + " scaleVerified=false readStatus=" + status;
            if (reading.Valid) line += " fearRaw=" + Num(reading.Raw) + " fearNormalized=" + Num(reading.Normalized);
            return line;
        }

        public static string InsanityLine(MoodReading reading)
        {
            string status = reading.Status.ToString();
            string line = "CEGA outcome: Insanity.SourceStatus op=insanity-read stage=" + status + " reason=" + status + " sourceKind=insanity scaleVerified=false readStatus=" + status;
            if (reading.Valid) line += " insanityRaw=" + Num(reading.Raw) + " insanityNormalized=" + Num(reading.Normalized);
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

        public static string SlotState(bool present, bool active, bool enabled, bool playing, bool held, bool pending, bool expired)
        {
            if (!present) return "Missing";
            if (expired) return "Releasing";
            if (pending) return "WaitingPulse";
            if (playing && held) return "Playing";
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
        public long PublishedId;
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
        long openPrevSlot = long.MinValue;
        bool emitRound;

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

        public int Service(long nowMs, bool allowed, MoodSample sample, bool haveSample, string[] lines, bool flush)
        {
            if (!allowed) return 0;
            if (OriginMs < 0) OriginMs = nowMs;
            long slot = (nowMs - OriginMs) / 1000;
            int count = 0;
            int emptyWindows = 0;
            if (slot <= LastSlot)
            {
                if (flush && (OpenCaptured > 0 || OpenMissed > 0))
                {
                    emitRound = true;
                    count = CloseWindow(lines, 0, ref emptyWindows, false);
                    emitRound = false;
                    return count;
                }
                return 0;
            }
            long next = LastSlot < 0 ? 0 : LastSlot + 1;
            if (slot - next > 64)
            {
                long target = (slot / 15) * 15;
                long skipped = target > next ? (target - next) / 15 : 0;
                if (skipped > 0 && count < lines.Length)
                {
                    lines[count++] = "CEGA outcome: Horror.SamplingGap op=horror-gap stage=gap reason=suspend expected=" + (skipped * 15).ToString() + " missed=" + (skipped * 15).ToString() + " captured=0";
                    LastGap = lines[count - 1];
                }
                next = target > next ? target : next;
                WindowIndex = next / 15;
                ResetOpen();
            }
            while (next < slot)
            {
                if (next / 15 != WindowIndex)
                {
                    count = CloseWindow(lines, count, ref emptyWindows, true);
                    WindowIndex = next / 15;
                }
                OpenMissed++;
                next++;
            }
            if (slot / 15 != WindowIndex)
            {
                count = CloseWindow(lines, count, ref emptyWindows, true);
                WindowIndex = slot / 15;
            }
            if (OpenCaptured == 0 && OpenMissed == 0) openStartMs = OriginMs + slot * 1000;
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
            if (haveSample && count < lines.Length) count = AppendStatus(sample, lines, count);
            if (haveSample && prior >= 0 && sample.IntensityLevel >= 0 && sample.IntensityLevel != prior)
                count = AppendLevels(prior, sample.IntensityLevel, lines, count);
            if (flush)
            {
                emitRound = true;
                count = CloseWindow(lines, count, ref emptyWindows, false);
                emitRound = false;
            }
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
                return;
            }
            FearReading = sample.FearValid ? HorrorScale.MoodReading.FromRange(sample.FearRaw, 0f, 1f) : HorrorScale.MoodReading.Unknown(Absent(sample.FearStatus));
            InsanityReading = sample.InsanityValid ? HorrorScale.MoodReading.FromRange(sample.InsanityRaw, 0f, 100f) : HorrorScale.MoodReading.Unknown(Absent(sample.InsanityStatus));
            Gameplay = HorrorScale.IntensityResult.From(InsanityReading, FearReading);
            Latest = sample;
            HasLatest = true;
            bool adjacent = openPrevSlot != long.MinValue && slot == openPrevSlot + 1;
            openFear.Add(sample.FearValid, sample.FearRaw, adjacent);
            openInsanity.Add(sample.InsanityValid, sample.InsanityRaw, adjacent);
            openIntensity.Add(sample.Intensity >= 0f, sample.Intensity < 0f ? 0f : sample.Intensity, adjacent);
            if (!sample.Landed)
            {
                RoundFear.BreakChain();
                RoundInsanity.BreakChain();
            }
            else if (sample.RoundGeneration > 0)
            {
                if (RoundSeen != sample.RoundGeneration)
                {
                    RoundFear = new MoodSeries();
                    RoundInsanity = new MoodSeries();
                    RoundSeen = sample.RoundGeneration;
                }
                RoundFear.Add(sample.FearValid, sample.FearRaw, adjacent);
                RoundInsanity.Add(sample.InsanityValid, sample.InsanityRaw, adjacent);
            }
            openPrevSlot = slot;
            if (sample.IntensityLevel >= 0) LastLevel = sample.IntensityLevel;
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
            GateLanding = GateShip = GateAttack = GateDamage = GateCooldown = 0;
            GateUnavailable = GateBelow = GateCandidate = GateStarted = GateAllowed = 0;
            openFear.ClearAggregates();
            openFear.BreakChain();
            openInsanity.ClearAggregates();
            openInsanity.BreakChain();
            openIntensity.ClearAggregates();
            openIntensity.BreakChain();
            openPrevSlot = long.MinValue;
        }

        int CloseWindow(string[] lines, int count, ref int emptyWindows, bool complete)
        {
            int captured = OpenCaptured;
            int missed = OpenMissed;
            int expected = complete ? 15 : captured + missed;
            if (complete && captured + missed < expected) missed += expected - captured - missed;
            if (!complete && expected < captured + missed) expected = captured + missed;
            if (missed < 0) missed = 0;
            string line = CoverageLine(expected, captured, missed, complete);
            PublishedId++;
            LastCoverage = line;
            if (captured == 0) emptyWindows++;
            if (!(captured == 0 && emptyWindows > 4) && count < lines.Length) lines[count++] = line;
            if (count < lines.Length) lines[count++] = GateLine();
            if (emitRound && count < lines.Length) lines[count++] = RoundLine();
            ResetOpen();
            return count;
        }

        string CoverageLine(int expected, int captured, int missed, bool complete)
        {
            string sampling = expected == 0 ? "null" : HorrorScale.Num4(captured / (double)expected);
            string fearCoverage = captured == 0 ? "null" : HorrorScale.Num4(OpenFearValid / (double)captured);
            string insanityCoverage = captured == 0 ? "null" : HorrorScale.Num4(OpenInsanityValid / (double)captured);
            string total = expected == 0 ? "null" : HorrorScale.Num4(OpenBothValid / (double)expected);
            long start = complete ? OriginMs + WindowIndex * 15000 : (openStartMs < 0 ? OriginMs : openStartMs);
            long end = complete ? start + 15000 : LastSampleMs;
            if (end < start) end = start;
            return "CEGA outcome: Horror.IntensityWindow op=horror-window-" + PublishedId.ToString() + " stage=aggregate reason=observed_context windowId=" + PublishedId.ToString()
                + " windowStartMs=" + start.ToString() + " windowEndMs=" + end.ToString()
                + " expectedSamples=" + expected.ToString() + " captured=" + captured.ToString() + " missed=" + missed.ToString()
                + " samplingCoverage=" + sampling + " sourceCoverage=" + fearCoverage + " fearCoverage=" + fearCoverage + " insanityCoverage=" + insanityCoverage + " totalCoverage=" + total
                + " fearValid=" + OpenFearValid.ToString() + " insanityValid=" + OpenInsanityValid.ToString()
                + " intensityValid=" + OpenIntensityValid.ToString() + " bothValid=" + OpenBothValid.ToString()
                + " fearStart=" + Point(openFear.Has, openFear.Start) + " fearEnd=" + Point(openFear.Has, openFear.End)
                + " fearMin=" + Point(openFear.Has, openFear.Min) + " fearMax=" + Point(openFear.Has, openFear.Max)
                + " fearMean=" + Mean(openFear) + " fearRise=" + HorrorScale.Num(openFear.Rise) + " fearDecay=" + HorrorScale.Num(openFear.Decay)
                + " insanityStart=" + Point(openInsanity.Has, openInsanity.Start) + " insanityEnd=" + Point(openInsanity.Has, openInsanity.End)
                + " insanityMean=" + Mean(openInsanity)
                + " intensityMean=" + Mean(openIntensity) + " intensityMax=" + Point(openIntensity.Has, openIntensity.Max);
        }

        static string Mean(MoodSeries series)
        {
            if (!series.Has || series.Valid <= 0) return "null";
            return Point(true, series.Sum / series.Valid);
        }

        static string Point(bool has, float value)
        {
            if (!has || float.IsNaN(value)) return "null";
            return HorrorScale.Num(value);
        }

        public static bool ShouldRead(bool horrorOn, bool report) { return horrorOn || report; }

        public int Push(MoodSample sample, float now, bool flush, bool report, string[] lines)
        {
            LastSample = now;
            Latest = sample;
            HasLatest = true;
            FearReading = sample.FearValid ? HorrorScale.MoodReading.FromRange(sample.FearRaw, 0f, 1f) : HorrorScale.MoodReading.Unknown(sample.FearStatus);
            InsanityReading = sample.InsanityValid ? HorrorScale.MoodReading.FromRange(sample.InsanityRaw, 0f, 100f) : HorrorScale.MoodReading.Unknown(sample.InsanityStatus);
            if (WindowStart < 0f) WindowStart = now;
            Expected++;
            bool sameRound = RoundSeen == int.MinValue || sample.RoundGeneration == RoundSeen;
            if (!sameRound)
            {
                Fear.BreakChain();
                Insanity.BreakChain();
                RoundFear.BreakChain();
                RoundInsanity.BreakChain();
            }
            RoundSeen = sample.RoundGeneration;
            Fear.Add(sample.FearValid, sample.FearRaw, sameRound);
            Insanity.Add(sample.InsanityValid, sample.InsanityRaw, sameRound);
            RoundFear.Add(sample.FearValid, sample.FearRaw, sameRound);
            RoundInsanity.Add(sample.InsanityValid, sample.InsanityRaw, sameRound);
            int count = 0;
            if (report) count = AppendStatus(sample, lines, count);
            if (report && LastLevel >= 0 && sample.IntensityLevel >= 0 && sample.IntensityLevel != LastLevel)
                count = AppendLevels(LastLevel, sample.IntensityLevel, lines, count);
            if (sample.IntensityLevel >= 0) LastLevel = sample.IntensityLevel;
            else LastLevel = -2;
            bool elapsed = now - WindowStart >= Window - 0.001f;
            if (report && (elapsed || flush) && count < lines.Length)
            {
                lines[count++] = WindowLine(sample.Context);
                if (count < lines.Length) lines[count++] = GateLine();
                if (flush && count < lines.Length) lines[count++] = RoundLine();
                ClearWindow();
                WindowStart = now;
            }
            else if (elapsed || flush) ClearWindow();
            if (flush) ClearRound();
            return count;
        }

        public void AddGate(string reason, float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            if (seconds > 2f) seconds = 2f;
            if (reason == "Allowed" || reason == "started") AllowedTime += seconds;
            else BlockedTime += seconds;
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
            string fearStatus = sample.FearStatus.ToString();
            string insanityStatus = sample.InsanityStatus.ToString();
            if (fearStatus != LastFearStatus && count < lines.Length)
            {
                LastFearStatus = fearStatus;
                lines[count++] = HorrorScale.FearLine(FearReading, FearSourceKind, FearModPresent);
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
            return "CEGA outcome: Horror.GateWindow op=horror-gate stage=window reason=observed_context landingGrace=" + GateLanding.ToString()
                + " onShip=" + GateShip.ToString() + " underAttack=" + GateAttack.ToString() + " recentDamage=" + GateDamage.ToString()
                + " cooldown=" + GateCooldown.ToString() + " sourceUnavailable=" + GateUnavailable.ToString() + " belowThreshold=" + GateBelow.ToString()
                + " noCandidate=" + GateCandidate.ToString() + " started=" + GateStarted.ToString() + " allowed=" + GateAllowed.ToString();
        }

        string RoundLine()
        {
            string line = "CEGA outcome: Horror.RoundSummary op=horror-round stage=ended reason=observed_context attribution=observed_context";
            line += SeriesText("fear", RoundFear, RoundFear.Valid + RoundFear.Invalid);
            line += SeriesText("insanity", RoundInsanity, RoundInsanity.Valid + RoundInsanity.Invalid);
            return line;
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
        public const int Count = 16;

        static readonly float[] minimum = new float[]
        {
            0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f, 0.20f,
            0.40f, 0.40f, 0.60f, 0.60f, 0.70f, 0.80f
        };
        static readonly bool[] visual = new bool[]
        {
            false, false, false, false, false, false, false, false, false, false,
            true, true, true, true, true, true
        };
        static readonly float[] lifeMin = new float[]
        {
            0.4f, 0.6f, 0.5f, 0.4f, 0.3f, 0.2f, 0.4f, 0.5f, 0.4f, 0.8f,
            0.3f, 0.5f, 0.8f, 2f, 2f, 0.2f
        };
        static readonly float[] lifeMax = new float[]
        {
            0.8f, 1.2f, 0.9f, 0.8f, 0.6f, 0.4f, 0.8f, 0.9f, 0.7f, 1.4f,
            0.8f, 1.5f, 2.5f, 5f, 5f, 1f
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
            if (failures <= 1) return 2f;
            if (failures == 2) return 5f;
            return 15f;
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

        public bool ReleaseIdle(int slot)
        {
            if (slot < 0 || slot >= Owner.Length || !Held(slot)) return false;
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

        public static bool Spot(bool visualEvent, float distance, float cameraDot, bool surface, bool clear)
        {
            if (!visualEvent) return true;
            if (distance < 5f || cameraDot > 0.25f) return false;
            return surface && clear;
        }

        public static bool ItemGone(float distance, float age, float life)
        {
            if (age >= life) return true;
            return distance <= 2f;
        }
    }
}
