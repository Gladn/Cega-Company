using System;

namespace CEGACompany
{
    internal static class VoicePolicy
    {
        internal const float StealthMin = 90f;
        internal const float StealthMax = 180f;
        internal const float SocialMin = 12f;
        internal const float SocialMax = 30f;
        internal const float AggressiveMin = 40f;
        internal const float AggressiveMax = 90f;
        internal const float ImpersonatorMin = 12f;
        internal const float ImpersonatorMax = 30f;
        internal const float NeutralMin = 18f;
        internal const float NeutralMax = 40f;
        internal const float SlimeMin = 20f;
        internal const float SlimeMax = 45f;

        internal static string Profile(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return "Neutral";
            if (typeName == "BlobAI") return "Slime";
            if (Contains(typeName, "Masked")) return "Impersonator";
            if (Contains(typeName, "Flowerman") || Contains(typeName, "Bracken") || Contains(typeName, "DressGirl") || Contains(typeName, "Centipede")) return "Stealth";
            if (Contains(typeName, "HoarderBug") || Contains(typeName, "HoardingBug") || Contains(typeName, "Baboon")) return "Social";
            if (typeName == "PufferAI" || typeName == "ClaySurgeonAI" || typeName == "BushWolfAI") return "Neutral";
            if (Contains(typeName, "Crawler") || Contains(typeName, "ForestGiant") || Contains(typeName, "Nutcracker")) return "Aggressive";
            if (Contains(typeName, "ButlerBees") || Contains(typeName, "RedLocust") || Contains(typeName, "DocileLocust") || Contains(typeName, "Doublewing") || Contains(typeName, "FlowerSnake") || Contains(typeName, "SandWorm") || Contains(typeName, "GiantKiwi") || Contains(typeName, "Hydrogere")) return "Silent";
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
            public int Exposed;
            static readonly string[] ProfileNames = { "Impersonator", "Social", "Neutral", "Aggressive", "Stealth", "Slime", "Silent" };
            readonly int[] presentCount = new int[7];
            readonly int[] callbackCount = new int[7];
            readonly int[] readyCount = new int[7];
            readonly int[] unobservedCount = new int[7];
            readonly int[] exposedCount = new int[7];
            static readonly string[] EnemyNames = { "BlobAI", "FlowermanAI", "HoardingBugAI", "MaskedPlayerEnemy" };
            readonly int[] enemyPresent = new int[4];
            readonly int[] enemyReady = new int[4];
            readonly int[] enemyCallbacks = new int[4];
            readonly int[] seenId = new int[64];
            int seenCount;
            readonly int[] eligibleCount = new int[7];
            readonly int[] dueCount = new int[7];
            readonly int[] selectedCount = new int[7];
            readonly int[] submittedCount = new int[7];
            readonly int[] completedCount = new int[7];
            readonly int[] deniedCount = new int[7];
            readonly int[] denyFair = new int[7];
            readonly int[] denyRange = new int[7];
            readonly int[] denySample = new int[7];
            readonly int[] denyClip = new int[7];
            readonly int[] denyInactive = new int[7];
            readonly int[] denyAuthority = new int[7];
            string lastProfile = "Neutral";

            int Index(string profile)
            {
                for (int i = 0; i < ProfileNames.Length; i++) if (ProfileNames[i] == profile) return i;
                return -1;
            }

            public void Touch(string profile)
            {
                int index = Index(profile);
                if (index < 0) return;
                callbackCount[index]++;
                Last = ProfileNames[index];
            }

            public void NotePresent(string typeName, int id)
            {
                if (id == 0 || string.IsNullOrEmpty(typeName)) return;
                for (int i = 0; i < seenCount; i++) if (seenId[i] == id) return;
                if (seenCount >= seenId.Length) return;
                seenId[seenCount++] = id;
                int profile = Index(VoicePolicy.Profile(typeName));
                if (profile >= 0)
                {
                    presentCount[profile]++;
                    readyCount[profile]++;
                }
                int enemy = EnemyIndex(typeName);
                if (enemy >= 0)
                {
                    enemyPresent[enemy]++;
                    enemyReady[enemy]++;
                }
            }

            public void NoteReady(string typeName)
            {
                int profile = Index(VoicePolicy.Profile(typeName));
                if (profile >= 0) readyCount[profile]++;
                int enemy = EnemyIndex(typeName);
                if (enemy >= 0) enemyReady[enemy]++;
            }

            int EnemyIndex(string typeName)
            {
                if (typeName == "HoarderBugAI") typeName = "HoardingBugAI";
                for (int i = 0; i < EnemyNames.Length; i++) if (EnemyNames[i] == typeName) return i;
                return -1;
            }

            public void Mark(string profile, string kind)
            {
                int index = Index(profile);
                if (index < 0) return;
                lastProfile = ProfileNames[index];
                if (kind == "due") dueCount[index]++;
                else if (kind == "eligible") eligibleCount[index]++;
                else if (kind == "submitted") submittedCount[index]++;
            }

            public int Count(string profile, string kind)
            {
                int index = Index(profile);
                if (index < 0) return 0;
                if (kind == "present") return presentCount[index];
                if (kind == "callbacks") return callbackCount[index];
                if (kind == "componentReady") return readyCount[index];
                if (kind == "completionUnobserved") return unobservedCount[index];
                if (kind == "exposed") return exposedCount[index];
                if (kind == "eligible") return eligibleCount[index];
                if (kind == "due") return dueCount[index];
                if (kind == "selected") return selectedCount[index];
                if (kind == "submitted") return submittedCount[index];
                if (kind == "completed") return completedCount[index];
                if (kind == "denied") return deniedCount[index];
                if (kind == "denySample") return denySample[index];
                return 0;
            }

            public string ProfileLine(int index)
            {
                if (index < 0 || index >= ProfileNames.Length) return "";
                return "CEGA outcome: CreatureVoice.Window op=voice-type-" + ProfileNames[index] + " stage=aggregate profile=" + ProfileNames[index]
                    + " present=" + presentCount[index].ToString() + " callbacks=" + callbackCount[index].ToString()
                    + " componentReady=" + readyCount[index].ToString() + " completionUnobserved=" + unobservedCount[index].ToString()
                    + " exposed=" + exposedCount[index].ToString()
                    + " eligible=" + eligibleCount[index].ToString() + " due=" + dueCount[index].ToString()
                    + " selected=" + selectedCount[index].ToString() + " submitted=" + submittedCount[index].ToString()
                    + " completed=" + completedCount[index].ToString() + " denied=" + deniedCount[index].ToString()
                    + " denyFairness=" + denyFair[index].ToString() + " denyRange=" + denyRange[index].ToString()
                    + " denySample=" + denySample[index].ToString() + " denyClip=" + denyClip[index].ToString()
                    + " denyInactive=" + denyInactive[index].ToString() + " denyAuthority=" + denyAuthority[index].ToString()
                    + " reason=" + ProfileNames[index];
            }

            public void Expose(string profile)
            {
                Exposed++;
                int index = Index(profile);
                if (index >= 0) { exposedCount[index]++; lastProfile = ProfileNames[index]; }
                Last = profile ?? "none";
            }
            public string TypeLine(int index)
            {
                if (index < 0 || index >= EnemyNames.Length) return "";
                return "CEGA outcome: CreatureVoice.Window op=voice-enemy-" + EnemyNames[index] + " stage=aggregate enemyType=" + EnemyNames[index]
                    + " present=" + enemyPresent[index].ToString() + " componentReady=" + enemyReady[index].ToString()
                    + " callbacks=" + enemyCallbacks[index].ToString() + " reason=" + EnemyNames[index];
            }

            public int CountEnemy(string typeName, string kind)
            {
                int index = EnemyIndex(typeName);
                if (index < 0) return 0;
                if (kind == "present") return enemyPresent[index];
                if (kind == "componentReady") return enemyReady[index];
                if (kind == "callbacks") return enemyCallbacks[index];
                return 0;
            }

            public void Deny(string reason)
            {
                Deny("", reason);
            }

            public void Callback(string typeName)
            {
                Touch(VoicePolicy.Profile(typeName));
                int enemy = EnemyIndex(typeName);
                if (enemy >= 0) enemyCallbacks[enemy]++;
            }

            public void Deny(string typeName, string reason)
            {
                Denied++;
                Last = reason ?? "none";
                int index = -1;
                if (!string.IsNullOrEmpty(typeName))
                {
                    string profile = Index(typeName) >= 0 ? typeName : VoicePolicy.Profile(typeName);
                    index = Index(profile);
                }
                if (index < 0) return;
                deniedCount[index]++;
                if (reason == "fairness") denyFair[index]++;
                else if (reason == "out_of_range") denyRange[index]++;
                else if (reason == "no_sample") denySample[index]++;
                else if (reason == "invalid_clip") denyClip[index]++;
                else if (reason == "source_inactive") denyInactive[index]++;
                else if (reason == "wrong_authority") denyAuthority[index]++;
            }
            public void Allow() { Due++; Allowed++; }
            public void Select(string profile)
            {
                Selected++;
                int index = Index(profile);
                if (index >= 0) selectedCount[index]++;
                Last = profile ?? "none";
            }
            public void Start(string profile)
            {
                Started++;
                int index = Index(profile);
                if (index >= 0) unobservedCount[index]++;
                Last = profile ?? "none";
            }
            public void Reset()
            {
                Present = 0; Due = 0; Allowed = 0; Denied = 0; Selected = 0; Started = 0; Exposed = 0;
                seenCount = 0;
                for (int i = 0; i < enemyPresent.Length; i++) enemyPresent[i] = enemyReady[i] = enemyCallbacks[i] = 0;
                for (int i = 0; i < presentCount.Length; i++)
                {
                    presentCount[i] = callbackCount[i] = readyCount[i] = unobservedCount[i] = exposedCount[i] = eligibleCount[i] = dueCount[i] = 0;
                    selectedCount[i] = submittedCount[i] = completedCount[i] = deniedCount[i] = 0;
                    denyFair[i] = denyRange[i] = denySample[i] = denyClip[i] = denyInactive[i] = denyAuthority[i] = 0;
                }
            }
        }

        internal static readonly SpeechWindow Speech = new SpeechWindow();

        internal static bool HumanSpeech(string profile)
        {
            return profile != "Silent";
        }

        internal static float RetrySeconds(string reason)
        {
            if (reason == "silent") return 300f;
            if (reason == "out_of_range" || reason == "no_player") return 8f;
            if (reason == "no_sample" || reason == "donor_mismatch" || reason == "invalid_clip") return 5f;
            if (reason == "fairness") return 1f;
            return 8f;
        }

        internal static float Earlier(float nativeDue, float retryDue)
        {
            if (retryDue <= 0f || float.IsNaN(retryDue)) return nativeDue;
            if (nativeDue <= 0f || float.IsNaN(nativeDue)) return retryDue;
            return nativeDue < retryDue ? nativeDue : retryDue;
        }

        internal static int Pick(int[] ids, float[] due, int count, float now, int lastId)
        {
            int best = -1;
            int fallback = -1;
            float bestDue = float.MaxValue;
            float fallbackDue = float.MaxValue;
            if (ids == null || due == null) return -1;
            if (count > ids.Length) count = ids.Length;
            for (int i = 0; i < count; i++)
            {
                if (due[i] > now) continue;
                if (due[i] <= fallbackDue) { fallbackDue = due[i]; fallback = i; }
                if (ids[i] != lastId && due[i] <= bestDue) { bestDue = due[i]; best = i; }
            }
            return best >= 0 ? best : fallback;
        }

        internal static string ChooseSample(bool libraryReady, bool originalValid, bool donorMatches, bool customSound)
        {
            if (customSound) return "custom";
            if (libraryReady) return "library";
            if (originalValid && donorMatches) return "transient";
            if (originalValid) return "donor_mismatch";
            return "no_sample";
        }

        internal sealed class VoiceAdmission
        {
            readonly int[] tokens = new int[128];
            readonly int[] generations = new int[128];
            readonly int[] epochs = new int[128];
            readonly long[] due = new long[128];
            readonly long[] expires = new long[128];
            readonly bool[] ready = new bool[128];
            int count;

            public bool Admit(int token, int generation, long nowMs, bool alive)
            {
                return Admit(token, generation, 0, nowMs, alive);
            }

            public bool Admit(int token, int lobby, int epoch, long nowMs, bool alive)
            {
                for (int i = 0; i < count; )
                {
                    if (expires[i] <= nowMs || generations[i] != lobby || epochs[i] != epoch) { Drop(i); continue; }
                    i++;
                }
                if (!alive) { Remove(token); return false; }
                int index = Find(token);
                if (index < 0)
                {
                    if (count >= tokens.Length) return false;
                    index = count++;
                    tokens[index] = token;
                    generations[index] = lobby;
                    epochs[index] = epoch;
                    due[index] = nowMs;
                }
                expires[index] = nowMs + 2000;
                ready[index] = true;
                int winner = -1;
                long best = long.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if (!ready[i] || expires[i] <= nowMs) continue;
                    if (due[i] < best) { best = due[i]; winner = i; }
                }
                return winner >= 0 && tokens[winner] == token;
            }

            public void Release(int token)
            {
                Remove(token);
            }

            void Remove(int token)
            {
                for (int i = 0; i < count; )
                {
                    if (tokens[i] == token) { Drop(i); continue; }
                    i++;
                }
            }

            int Find(int token)
            {
                for (int i = 0; i < count; i++) if (tokens[i] == token) return i;
                return -1;
            }

            void Drop(int index)
            {
                int last = count - 1;
                tokens[index] = tokens[last];
                generations[index] = generations[last];
                epochs[index] = epochs[last];
                due[index] = due[last];
                expires[index] = expires[last];
                ready[index] = ready[last];
                count--;
            }
        }

        internal static bool SpendsGap(string reason)
        {
            return reason == "match" || reason == "headroom_limited" || reason == "legacy";
        }

        internal static class VoiceMatch
        {
            internal struct Result
            {
                public float Applied;
                public bool HeadroomLimited;
                public string Reason;
            }

            internal static float ClampBoostDb(float db)
            {
                if (float.IsNaN(db) || float.IsInfinity(db) || db < 0f) return 0f;
                if (db > 2f) return 2f;
                return db;
            }

            internal static Result Scale(float peak, float boostDb, bool mimic, bool validSpeech)
            {
                Result result = new Result();
                result.Applied = 1f;
                result.Reason = "match";
                if (!validSpeech) { result.Reason = "no_activity"; return result; }
                if (float.IsNaN(peak) || float.IsInfinity(peak) || peak <= 0f || peak > 1f) { result.Applied = 0f; result.Reason = "invalid"; return result; }
                float boost = mimic ? (float)Math.Pow(10.0, ClampBoostDb(boostDb) / 20.0) : 1f;
                float safe = 1f / peak;
                float applied = boost < safe ? boost : safe;
                if (applied < 1f) applied = 1f;
                result.Applied = applied;
                result.HeadroomLimited = applied + 0.0001f < boost;
                result.Reason = result.HeadroomLimited ? "headroom_limited" : "match";
                return result;
            }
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
            if (profile == "Slime") { min = SlimeMin; max = SlimeMax; }
            else if (profile == "Stealth") { min = StealthMin; max = StealthMax; }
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

        internal static class VoicePlayback
        {
            internal struct Plan
            {
                public bool Start;
                public float Gain;
                public float Volume;
                public float Pitch;
                public float RequestedBoostDb;
                public float AppliedBoostDb;
                public float Peak;
                public float ActiveRms;
                public bool HeadroomLimited;
                public bool ValidSpeech;
                public string Reason;
                public string ReferenceStage;
            }

            internal static Plan Prepare(float[] pcm, int rate, float boostDb, bool mimic, bool legacy, bool sourcePresent, bool sourceActive)
            {
                float peak;
                float rms;
                string activity;
                Analyze(pcm, 1, rate, out peak, out rms, out activity);
                float seconds = pcm == null || rate < 8000 ? 0f : pcm.Length / (float)rate;
                bool plausible = activity == "plausible";
                Plan plan = FromMeasures(peak, rms, plausible ? seconds : 0f, boostDb, mimic, legacy, sourcePresent, sourceActive && plausible, pcm != null && rate >= 8000 && activity != "invalid");
                if (!plausible) { plan.Start = false; plan.ValidSpeech = false; plan.Reason = activity == "invalid" ? "invalid_clip" : "no_activity"; plan.Gain = 1f; }
                return plan;
            }

            internal static void Analyze(float[] pcm, int channels, int rate, out float peak, out float rms, out string activity)
            {
                peak = 0f;
                rms = 0f;
                activity = "invalid";
                if (pcm == null || channels < 1 || rate < 8000) return;
                int frame = rate / 50;
                if (frame < 1) frame = 1;
                int step = frame * channels;
                if (pcm.Length < step) return;
                int frames = 0;
                double sum = 0d;
                float minAc = float.MaxValue;
                float maxAc = 0f;
                for (int offset = 0; offset < pcm.Length; )
                {
                    int remain = pcm.Length - offset;
                    int take = remain < step ? remain : step;
                    if (take < channels) break;
                    int used = take - (take % channels);
                    if (used < channels) break;
                    double mean = 0d;
                    int samples = used / channels;
                    for (int i = 0; i < used; i++)
                    {
                        float sample = pcm[offset + i];
                        if (float.IsNaN(sample) || float.IsInfinity(sample)) { peak = float.NaN; activity = "invalid"; return; }
                        float abs = sample < 0f ? -sample : sample;
                        if (abs > peak) peak = abs;
                        mean += sample;
                    }
                    mean /= used;
                    double energy = 0d;
                    for (int i = 0; i < used; i++)
                    {
                        double delta = pcm[offset + i] - mean;
                        energy += delta * delta;
                    }
                    float ac = (float)Math.Sqrt(energy / used);
                    if (ac < minAc) minAc = ac;
                    if (ac > maxAc) maxAc = ac;
                    sum += ac;
                    frames++;
                    offset += used;
                    if (samples < 1) break;
                }
                if (frames == 0) return;
                rms = (float)(sum / frames);
                if (peak < 0.00001f || maxAc < 0.00001f) activity = "no_signal";
                else if (frames >= 2 && maxAc - minAc > maxAc * 0.25f) activity = "plausible";
                else activity = "steady";
            }

            internal static Plan FromMeasures(float peak, float rms, float activeSeconds, float boostDb, bool mimic, bool legacy, bool sourcePresent, bool sourceActive, bool formatOk)
            {
                Plan plan = new Plan();
                plan.Volume = 1f;
                plan.Pitch = 1f;
                plan.Gain = 1f;
                plan.ReferenceStage = "encoder_input";
                plan.RequestedBoostDb = mimic ? VoiceMatch.ClampBoostDb(boostDb) : 0f;
                plan.Peak = peak;
                plan.ActiveRms = rms;
                if (!sourcePresent) { plan.Reason = "source_missing"; return plan; }
                if (!sourceActive) { plan.Reason = "source_inactive"; return plan; }
                if (!formatOk || float.IsNaN(peak) || float.IsInfinity(peak)) { plan.Reason = "invalid_clip"; return plan; }
                plan.ValidSpeech = activeSeconds >= 0.2f && peak > 0.00001f && peak <= 1f && rms > 0f;
                if (!plan.ValidSpeech) { plan.Reason = "no_activity"; return plan; }
                if (legacy) { plan.Start = true; plan.Reason = "legacy"; return plan; }
                VoiceMatch.Result scaled = VoiceMatch.Scale(peak, plan.RequestedBoostDb, mimic, true);
                if (scaled.Applied <= 0f) { plan.Reason = scaled.Reason; return plan; }
                plan.Gain = scaled.Applied;
                plan.AppliedBoostDb = scaled.Applied <= 0f ? 0f : (float)(20.0 * Math.Log10(scaled.Applied));
                plan.HeadroomLimited = scaled.HeadroomLimited;
                plan.Start = true;
                plan.Reason = scaled.Reason;
                return plan;
            }

            internal static string Line(Plan plan, string operation)
            {
                return "CEGA outcome: Voice.PlayResult op=" + operation
                    + " stage=" + (plan.Start ? "started" : "rejected")
                    + " reason=" + plan.Reason
                    + " requestedBoostDb=" + Num(plan.RequestedBoostDb)
                    + " appliedBoostDb=" + Num(plan.AppliedBoostDb)
                    + " inputPeak=" + Num(plan.Peak)
                    + " activeRms=" + Num(plan.ActiveRms)
                    + " referenceVerified=false headroomLimited=" + (plan.HeadroomLimited ? "true" : "false")
                    + " sourceKind=" + plan.ReferenceStage;
            }

            internal static string Num(float value)
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f) value = 0f;
                int scaled = (int)Math.Round(value * 100f);
                int whole = scaled / 100;
                int frac = scaled % 100;
                return whole.ToString() + "." + (frac < 10 ? "0" : "") + frac.ToString();
            }

        }
    }
}
