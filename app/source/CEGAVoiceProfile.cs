using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    internal static class VoiceProfile
    {
        private static ConfigEntry<float> maskedMin, maskedMax, otherMin, otherMax, mimicBoostDb;
        private static ConfigEntry<string> playbackMode;
        private static ConfigEntry<bool> profilesEnabled;
        private static ConfigEntry<bool> hideMasks, normalizeRecordings, libraryEnabled, libraryPersist, libraryDelete;
        private static ConfigEntry<int> libraryAge;
        private static FieldInfo voiceField, enemyField;
        private static ManualLogSource log;
        private static readonly Dictionary<int, float> rearms = new Dictionary<int, float>();
        private static EnemyAI attempting;
        private static bool normalizeSample;
        private static bool archiveSample;
        private const float VoiceRange = 30f;
        private const float ReferenceVolume = 0.8f;
        private const float TargetRms = 0.11f;
        private const float PeakLimit = 0.85f;
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static int voiceOp;
        internal static int CurrentPlaybackOp;
        static byte[][] pendingBroadcast;
        static int pendingOp;
        static int pendingEpoch;
        static int pendingActor;
        private static readonly Dictionary<int, string> clipUris = new Dictionary<int, string>();
        private sealed class Emitter { public AudioSource Source; }
        private sealed class MaskVisuals { public readonly List<Renderer> Renderers = new List<Renderer>(); }
        private static readonly ConditionalWeakTable<EnemyAI, Emitter> emitters = new ConditionalWeakTable<EnemyAI, Emitter>();
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, MaskVisuals> masks = new ConditionalWeakTable<MaskedPlayerEnemy, MaskVisuals>();

        internal static void Configure(ConfigFile config, ManualLogSource logger)
        {
            log = logger;
            maskedMin = config.Bind("Voices", "MaskedMinimumSeconds", 12f, "Minimum Masked voice attempt interval.");
            maskedMax = config.Bind("Voices", "MaskedMaximumSeconds", 30f, "Maximum Masked voice attempt interval.");
            otherMin = config.Bind("Voices", "OtherMinimumSeconds", 18f, "Minimum interval for other enabled creatures.");
            otherMax = config.Bind("Voices", "OtherMaximumSeconds", 40f, "Maximum interval for other enabled creatures.");
            profilesEnabled = config.Bind("VoiceProfiles", "Enabled", true, "Use creature speech profiles with independent creature intervals.");
            playbackMode = config.Bind("Voices", "PlaybackMode", "MatchPlayer", "MatchPlayer keeps the original voice. LegacyNormalize is the old fixed-level option.");
            mimicBoostDb = config.Bind("Voices", "MimicBoostDb", 1f, "Extra mimic loudness in decibels, from 0 to 2.");
            normalizeRecordings = config.Bind("Voices", "NormalizeRecordings", false, "Legacy fixed-level playback. Ignored while PlaybackMode is MatchPlayer.");
            libraryEnabled = config.Bind("VoiceLibrary", "Enabled", true, "Keep short mimic phrases on this computer between sessions.");
            libraryPersist = config.Bind("VoiceLibrary", "PersistAcrossSessions", true, "Write crew phrases to disk. Requires VoiceLibrary/Enabled. Each speaker keeps their own voice, and the host keeps the shared shelf.");
            libraryDelete = config.Bind("VoiceLibrary", "DeleteOnDisable", true, "Delete the local voice library when VoiceLibrary/Enabled is false.");
            libraryAge = config.Bind("VoiceLibrary", "MaxAgeDays", 30, "Delete stored phrases older than this many days.");
            libraryEnabled.SettingChanged += OnLibraryChanged;
            libraryPersist.SettingChanged += OnLibraryChanged;
            libraryDelete.SettingChanged += OnLibraryChanged;
            libraryAge.SettingChanged += OnLibraryChanged;
            hideMasks = config.Bind("Appearance", "HideMaskedMasks", true, "Hide only Masked mask renderers and glowing eyes, keeping the body and AI.");
        }

        internal static void Install(Harmony harmony, Type behaviour)
        {
            voiceField = AccessTools.Field(behaviour, "audioSource"); enemyField = AccessTools.Field(behaviour, "ai");
            Type persistent = AccessTools.TypeByName("SkinwalkersCompat.SkinwalkerModPersistent");
            MethodInfo sample = null;
            if (persistent != null) foreach (MethodInfo m in AccessTools.GetDeclaredMethods(persistent))
                if (m.Name == "TryGetSample" && m.GetParameters().Length == 2) sample = m;
            if (voiceField == null || enemyField == null || sample == null) throw new MissingMethodException("Skinwalkers voice profile targets changed.");
            harmony.Patch(AccessTools.Method(behaviour, "Initialize"), postfix: new HarmonyMethod(typeof(VoiceProfile), "AttachVoice"));
            harmony.Patch(AccessTools.Method(behaviour, "AttemptPlaySound"),
                prefix: new HarmonyMethod(typeof(VoiceProfile), "BeforeAttempt"),
                postfix: new HarmonyMethod(typeof(VoiceProfile), "AfterAttempt"),
                transpiler: new HarmonyMethod(typeof(VoiceProfile), "MatchPlaybackLevel"),
                finalizer: new HarmonyMethod(typeof(VoiceProfile), "CloseAttempt"),
                ilmanipulator: null);
            harmony.Patch(sample, postfix: new HarmonyMethod(typeof(VoiceProfile), "CompleteSample"));
            Type multimedia = AccessTools.TypeByName("UnityEngine.Networking.UnityWebRequestMultimedia");
            MethodInfo loadClip = multimedia == null ? null : AccessTools.Method(multimedia, "GetAudioClip", new[] { typeof(string), typeof(AudioType) });
            Type handler = AccessTools.TypeByName("UnityEngine.Networking.DownloadHandlerAudioClip");
            MethodInfo content = handler == null ? null : AccessTools.Method(handler, "GetContent");
            if (loadClip != null && content != null)
            {
                harmony.Patch(loadClip, postfix: new HarmonyMethod(typeof(VoiceProfile), "RememberAudioUri"));
                harmony.Patch(content, postfix: new HarmonyMethod(typeof(VoiceProfile), "NameLoadedClip"));
            }
            foreach (string method in new string[] { "Update", "SetMaskType", "SetMaskGlow", "SetVisibilityOfMaskedEnemy" })
                harmony.Patch(AccessTools.Method(typeof(MaskedPlayerEnemy), method), postfix: new HarmonyMethod(typeof(VoiceProfile), "HideMaskVisuals"));
        }

        internal static bool LibraryEnabled { get { return libraryEnabled != null && libraryEnabled.Value; } }
        internal static bool LibraryPersist { get { return libraryPersist != null && libraryPersist.Value; } }
        internal static bool LibraryDeleteOnDisable { get { return libraryDelete == null || libraryDelete.Value; } }
        internal static int LibraryMaxAge { get { int days = libraryAge == null ? 30 : libraryAge.Value; if (days < 1) return 1; if (days > 365) return 365; return days; } }

        private static void OnLibraryChanged(object sender, EventArgs args)
        {
            LocalVoiceCapture.Discard();
            string peer = VoiceLibrary.LocalPeer;
            if (peer == null || peer.Length == 0) peer = VoiceLibrary.ReadLocalPeerFile();
            VoiceLibrary.Open(LibraryEnabled, LibraryPersist, LibraryDeleteOnDisable, LibraryMaxAge, VoiceLibrary.DefaultDirectory(), peer);
            if (VoiceLibrary.LastStatus == "delete-failed" && log != null) log.LogWarning("Voice library files could not be deleted.");
        }

        internal static float Delay(EnemyAI enemy)
        {
            bool masked = enemy is MaskedPlayerEnemy;
            string profile = enemy == null ? "Neutral" : VoicePolicy.Profile(enemy.GetType().Name);
            bool enabled = profilesEnabled == null || profilesEnabled.Value;
            float min = masked ? maskedMin.Value : otherMin.Value;
            float max = masked ? maskedMax.Value : otherMax.Value;
            return VoicePolicy.AdjustVoiceInterval(profile, UnityEngine.Random.value, enabled, min, max);
        }

        private static void AttachVoice(object __instance, EnemyAI __0) { EnsureVoice(__instance, __0); }
        private static void EnsureVoice(object behaviour, EnemyAI enemy)
        {
            if (enemy == null) return;
            Emitter emitter = emitters.GetValue(enemy, delegate(EnemyAI key) { return new Emitter(); });
            if (emitter.Source == null)
            {
                GameObject child = new GameObject("CEGA Creature Voice"); child.transform.SetParent(enemy.transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                ConfigureEmitter(source);
                emitter.Source = source;
            }
            ConfigureEmitter(emitter.Source);
            voiceField.SetValue(behaviour, emitter.Source);
        }
        private sealed class VoiceSlot
        {
            public float NextAttempt;
            public int Attempts;
            public int Plays;
        }
        private static readonly ConditionalWeakTable<EnemyAI, VoiceSlot> voiceSlots = new ConditionalWeakTable<EnemyAI, VoiceSlot>();
        private static int seenCreatures;
        private static float nextVoiceReport;

        private static bool BeforeAttempt(object __instance)
        {
            AfterAttempt();
            VoicePolicy.Speech.See();
            if (Time.time >= nextVoiceReport) PublishSpeech();
            EnemyAI enemy = enemyField.GetValue(__instance) as EnemyAI;
            if (enemy == null) return false;
            string enemyType = enemy.GetType().Name;
            VoicePolicy.Speech.NotePresent(enemyType, enemy.GetInstanceID());
            VoicePolicy.Speech.Callback(enemyType);
            VoiceSlot slot = voiceSlots.GetValue(enemy, delegate(EnemyAI key) { seenCreatures++; return new VoiceSlot(); });
            bool profilesOn = profilesEnabled == null || profilesEnabled.Value;
            string speechProfile = VoicePolicy.Profile(enemyType);
            VoicePolicy.Speech.Expose(speechProfile);
            if (profilesOn && Time.time < slot.NextAttempt) { VoicePolicy.Speech.Deny(enemyType, "cooldown_local"); return false; }
            VoicePolicy.Speech.Mark(speechProfile, "due");
            if (profilesOn)
            {
                VoicePolicy.Gate gate = CreatureVoiceState.Read(enemy);
                int bait = BaitBridge.State(enemy);
                bool baitActive = bait == 1;
                bool baitUnknown = bait < 0 && speechProfile == "Stealth";
                if (baitUnknown || !VoicePolicy.MayStart(speechProfile, gate.Known, gate.Stalking, gate.Attacking, baitActive))
                {
                    Arm(enemy, speechProfile == "Silent" ? "silent" : "state_unknown");
                    slot.NextAttempt = Time.time + VoicePolicy.RetrySeconds(speechProfile == "Silent" ? "silent" : "state_unknown");
                    string block = baitUnknown ? "bait_state_unknown" : baitActive ? "bait_active" : speechProfile == "Silent" ? "silent" : (gate.Known ? "state_blocked" : "ai_state_unknown");
                    NoteBlocked(speechProfile, block);
                    VoicePolicy.Speech.Deny(enemyType, block);
                    return false;
                }
                VoicePolicy.Speech.Mark(speechProfile, "eligible");
            }
            if (enemy is MaskedPlayerEnemy && RemoteClient()) { VoicePolicy.Speech.Deny(enemyType, "wrong_authority"); return false; }
            if (enemy.isEnemyDead) { VoicePolicy.Speech.Deny(enemyType, "dead"); return false; }
            if (!HeardByPlayer(enemy))
            {
                slot.NextAttempt = Time.time + 2f;
                VoicePolicy.Speech.Deny(enemyType, "out_of_range");
                return false;
            }
            VoicePolicy.Speech.Allow();
            EnsureVoice(__instance, enemy); attempting = enemy; return true;
        }

        private static bool RemoteClient()
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && !manager.IsServer;
        }

        private static bool HeardByPlayer(EnemyAI enemy)
        {
            if (enemy == null) return false;
            StartOfRound round = StartOfRound.Instance;
            if (round == null) return false;
            if (!RemoteClient() && round.allPlayerScripts != null)
            {
                for (int i = 0; i < round.allPlayerScripts.Length; i++)
                {
                    PlayerControllerB player = round.allPlayerScripts[i];
                    if (player == null || !player.isPlayerControlled) continue;
                    if ((enemy.transform.position - player.transform.position).sqrMagnitude < VoiceRange * VoiceRange) return true;
                }
                return false;
            }
            if (round.localPlayerController == null) return false;
            Transform listener = round.localPlayerController.isPlayerDead
                ? (round.spectateCamera == null ? null : round.spectateCamera.transform)
                : round.localPlayerController.transform;
            if (listener == null) return false;
            return (enemy.transform.position - listener.position).sqrMagnitude < VoiceRange * VoiceRange;
        }

        private static float nextBlockNote;
        private static void PublishSpeech()
        {
            nextVoiceReport = Time.time + 60f;
            if (log == null) return;
            VoicePolicy.SpeechWindow speech = VoicePolicy.Speech;
            log.LogInfo("CEGA outcome: CreatureVoice.Window op=voice-window stage=aggregate attempts=" + speech.Started.ToString() + " pack=" + seenCreatures.ToString() + " reason=" + speech.Last + " gate=" + speech.Denied.ToString());
            for (int i = 0; i < 7; i++) log.LogInfo(speech.ProfileLine(i));
            for (int i = 0; i < 4; i++) log.LogInfo(speech.TypeLine(i));
            speech.Reset();
        }

        private static void NoteBlocked(string profile, string reason)
        {
            if (log == null || Time.time < nextBlockNote) return;
            nextBlockNote = Time.time + 30f;
            log.LogInfo("CEGA outcome: CreatureVoice.Rejected op=voice-policy stage=skipped reason=" + reason + " profile=" + profile);
        }
        private static void AfterAttempt()
        {
            if (pendingBroadcast != null) { pendingBroadcast = null; pendingOp = 0; pendingActor = 0; }
            attempting = null;
            normalizeSample = false;
            archiveSample = false;
        }

        private static Exception CloseAttempt(Exception __exception)
        {
            AfterAttempt();
            return __exception;
        }

        private static void CompleteSample(ref AudioClip __0, ref bool __1, ref bool __result)
        {
            bool fromLibrary = false;
            bool accounted = false;
            if (attempting is MaskedPlayerEnemy && !RemoteClient())
            {
                var mimic = (MaskedPlayerEnemy)attempting;
                AudioClip original = __0;
                bool originalValid = __result && original != null;
                bool custom = original != null && original.name != null && original.name.IndexOf("Custom", StringComparison.OrdinalIgnoreCase) >= 0;
                int owner = mimic.GetInstanceID();
                voiceOp++;
                CurrentPlaybackOp = voiceOp;
                VoiceLibrary.Phrase phrase = PhraseForMimic(mimic, owner);
                VoiceLibrary.WireClip shared = phrase == null ? null : SharedClip(phrase, mimic.NetworkObjectId);
                bool libraryReady = shared != null && shared.Pcm != null;
                bool donorMatches = mimic.mimickingPlayer == null || libraryReady;
                string choice = VoicePolicy.ChooseSample(libraryReady, originalValid, donorMatches, custom);
                if (choice == "library")
                {
                    __0 = VoiceLibrary.ClipFromSamples(shared.Pcm, shared.Frequency, owner);
                    __result = fromLibrary = __0 != null;
                    __1 = false;
                    if (!__result)
                    {
                        pendingBroadcast = null;
                        HoldOff(mimic, "invalid_clip");
                        accounted = true;
                    }
                }
                else if (choice == "transient")
                {
                    __0 = original;
                    __result = true;
                }
                else
                {
                    pendingBroadcast = null;
                    bool clipPresent = original != null;
                    string failure = VoicePolicy.SampleFailure(clipPresent, originalValid, donorMatches, libraryReady, true);
                    __0 = null;
                    __result = false;
                    HoldOff(mimic, failure);
                    accounted = true;
                }
                if (choice == "transient")
                {
                    pendingBroadcast = null;
                    __0 = null;
                    __result = false;
                    HoldOff(mimic, "donor_unavailable");
                    accounted = true;
                }
            }
            // Ordinary creatures keep native samples when available, otherwise use
            // the existing enabled CEGA library with a separate clip per emitter.
            if (attempting != null && !(attempting is MaskedPlayerEnemy) &&
                (!__result || __0 == null) && LibraryEnabled &&
                VoicePolicy.Profile(attempting.GetType().Name) != "Silent")
            {
                Emitter emitter;
                if (emitters.TryGetValue(attempting, out emitter) && emitter.Source != null)
                {
                    int owner = emitter.Source.GetInstanceID();
                    AudioClip fallback = VoiceLibrary.LibraryVoiceAllowed(owner) ? VoiceLibrary.ChooseClip(owner) : null;
                    if (fallback != null)
                    {
                        __0 = fallback;
                        __result = fromLibrary = true;
                        __1 = false;
                        if (log != null) log.LogInfo("CEGA outcome: CreatureVoice.LibraryFallback enemyType=" + attempting.GetType().Name + " stage=selected");
                    }
                }
            }
            SampleTaken(__result, ref __1);
            if (fromLibrary) normalizeSample = LegacyNormalize();
            if (!__result && attempting != null && !accounted)
                HoldOff(attempting, VoicePolicy.SampleFailure(__0 != null, false, true, true, false));
        }
        private static void SampleTaken(bool __result, ref bool shouldDestroyAfterPlay)
        {
            if (!__result || attempting == null) return;
            // Skinwalkers consumes recorded samples; custom sounds stay in its cache.
            archiveSample = shouldDestroyAfterPlay;
            normalizeSample = LegacyNormalize() && shouldDestroyAfterPlay;
            string profile = VoicePolicy.Profile(attempting.GetType().Name);
            VoiceSlot slot = voiceSlots.GetValue(attempting, delegate(EnemyAI key) { return new VoiceSlot(); });
            slot.NextAttempt = Time.time;
            slot.Attempts++;
            if (!(attempting is MaskedPlayerEnemy)) voiceOp++;
            VoicePolicy.Speech.Select(profile);
            if (log != null && Time.time >= nextVoiceReport) PublishSpeech();
            if (log != null && attempting is MaskedPlayerEnemy) log.LogInfo("CEGA outcome: Mimic.VoiceSelected op=voice-" + voiceOp.ToString() + " stage=selected profile=" + profile);
        }

        private static IEnumerable<CodeInstruction> MatchPlaybackLevel(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.Method(typeof(AudioSource), "PlayOneShot", new[] { typeof(AudioClip) });
            MethodInfo replacement = AccessTools.Method(typeof(VoiceProfile), "PlayCreatureSample");
            int calls = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(original))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                    calls++;
                }
                yield return instruction;
            }
            if (calls != 1) throw new InvalidProgramException("Expected one Skinwalkers voice playback call.");
        }

        private static void PlayCreatureSample(AudioSource source, AudioClip clip)
        {
            AudioClip played = clip;
            if (archiveSample)
            {
                VoiceLibrary.Remember(clip, SpeakerOf(clip));
                int owner = MimicOwner(source);
                if (!(attempting is MaskedPlayerEnemy) && VoiceLibrary.LibraryVoiceAllowed(owner))
                {
                    AudioClip stored = VoiceLibrary.ChooseClip(owner);
                    if (stored != null) played = stored;
                }
            }
            if (source == null || played == null || !source.enabled || !source.gameObject.activeInHierarchy)
            {
                string block = source == null || played == null ? "invalid_clip" : "source_inactive";
                if (attempting != null)
                {
                    Arm(attempting, block);
                    VoicePolicy.Speech.Deny(attempting.GetType().Name, block);
                }
                pendingBroadcast = null;
                pendingOp = 0;
                return;
            }
            float peak;
            float rms;
            float active;
            string activity;
            bool finite = TryActivity(played, out peak, out rms, out active, out activity);
            bool mimic = attempting is MaskedPlayerEnemy;
            bool plausible = activity == "plausible";
            VoicePolicy.VoicePlayback.Plan plan = VoicePolicy.VoicePlayback.FromMeasures(peak, rms, plausible ? active : 0f, mimicBoostDb == null ? 1f : mimicBoostDb.Value, mimic, LegacyNormalize(), true, plausible, finite && activity != "invalid");
            if (!plausible) { plan.Start = false; plan.ValidSpeech = false; plan.Reason = activity == "invalid" || !finite ? "invalid_clip" : "no_activity"; }
            float scale = plan.Gain;
            if (plan.Reason == "legacy") scale = RecordingGain(played);
            if (!plan.Start)
            {
                pendingBroadcast = null;
                pendingOp = 0;
                if (attempting != null)
                {
                    VoicePolicy.Speech.Deny(attempting.GetType().Name, plan.Reason);
                }
                Arm(attempting, plan.Reason);
                NotePlay(plan);
                return;
            }
            ConfigureEmitter(source);
            if (attempting != null) VoicePolicy.Speech.Select(VoicePolicy.Profile(attempting.GetType().Name));
            source.PlayOneShot(played, scale * UnityEngine.Random.Range(0.95f, 1.05f));
            if (attempting != null) VoicePolicy.Speech.Mark(VoicePolicy.Profile(attempting.GetType().Name), "submitted");
            NoteSuccess(attempting);
            NotePlay(plan);
            if (attempting != null) VoicePolicy.Speech.Start(VoicePolicy.Profile(attempting.GetType().Name));
            if (attempting != null)
            {
                VoiceSlot slot = voiceSlots.GetValue(attempting, delegate(EnemyAI key) { return new VoiceSlot(); });
                slot.Plays++;
            }
            if (log != null && attempting is MaskedPlayerEnemy) log.LogInfo("CEGA outcome: Mimic.VoicePlayStarted op=voice-" + voiceOp.ToString() + " stage=started");
        }

        private static void RememberAudioUri(string uri, object __result)
        {
            if (uri == null || __result == null || uri.IndexOf("Dissonance_Diagnostics", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (clipUris.Count > 32) clipUris.Clear();
            clipUris[System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(__result)] = uri;
        }

        private static void NameLoadedClip(object __0, AudioClip __result)
        {
            if (__0 == null || __result == null) return;
            int key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(__0);
            string uri;
            if (!clipUris.TryGetValue(key, out uri)) return;
            clipUris.Remove(key);
            string current = __result.name;
            if (current != null && (current.IndexOf("Decoded_", StringComparison.Ordinal) >= 0 || current.IndexOf("Output_", StringComparison.Ordinal) >= 0 || current.IndexOf("MicrophoneRawAudio", StringComparison.Ordinal) >= 0 || current.IndexOf("PreprocessorOutputAudio", StringComparison.Ordinal) >= 0))
                return;
            __result.name = uri;
        }

        private static VoiceLibrary.Phrase PhraseForMimic(MaskedPlayerEnemy mimic, int owner)
        {
            if (mimic.mimickingPlayer != null)
            {
                string donor = DonorPeer(mimic.mimickingPlayer);
                if (donor == null) return null;
                return VoiceLibrary.ChooseForDonor(donor);
            }
            if (!VoiceLibrary.LibraryVoiceAllowed(owner)) return null;
            return VoiceLibrary.ChooseForDonor(null);
        }

        private static string DonorPeer(PlayerControllerB player)
        {
            StartOfRound round = StartOfRound.Instance;
            if (round != null && player == round.localPlayerController) return VoiceLibrary.LocalPeer;
            return VoiceLibrary.PeerForClient(player.actualClientId);
        }

        private static VoiceLibrary.WireClip SharedClip(VoiceLibrary.Phrase phrase, ulong objectId)
        {
            byte[][] chunks = VoiceLibrary.PackPhrase(phrase, 3, objectId, CurrentPlaybackOp, VoiceLibrary.SharedEpoch);
            VoiceLibrary.WireClip shared = VoiceLibrary.Unpack(chunks);
            pendingBroadcast = shared != null ? chunks : null;
            pendingOp = shared != null ? CurrentPlaybackOp : 0;
            pendingEpoch = VoiceLibrary.SharedEpoch;
            pendingActor = attempting == null ? 0 : attempting.GetInstanceID();
            return shared;
        }

        internal static string PlayShared(MaskedPlayerEnemy mimic, float[] pcm, int frequency)
        {
            if (mimic == null) return "invalid_actor";
            if (pcm == null || pcm.Length == 0 || frequency < 8000) return "invalid_clip";
            AudioClip clip = VoiceLibrary.ClipFromSamples(pcm, frequency, mimic.GetInstanceID());
            if (clip == null) return "clip_creation_failed";
            AudioSource source = SharedSource(mimic);
            bool active = source != null && source.enabled && source.gameObject.activeInHierarchy;
            VoicePolicy.VoicePlayback.Plan plan = VoicePolicy.VoicePlayback.Prepare(pcm, frequency, mimicBoostDb == null ? 1f : mimicBoostDb.Value, true, LegacyNormalize(), source != null, active);
            if (!plan.Start) { NotePlay(plan); return plan.Reason; }
            float scale = plan.Reason == "legacy" ? RecordingGain(clip) : plan.Gain;
            try
            {
                ConfigureEmitter(source);
                source.PlayOneShot(clip, scale * UnityEngine.Random.Range(0.95f, 1.05f));
            }
            catch (Exception)
            {
                Arm(mimic, "exception");
                return "play_call_failed";
            }
            NoteSuccess(mimic);
            NotePlay(plan);
            return null;
        }

        static void ConfigureEmitter(AudioSource source)
        {
            if (source == null) return;
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = VoiceRange;
            source.dopplerLevel = 0f;
            source.volume = 1f;
            source.pitch = 1f;
            source.outputAudioMixerGroup = null;
        }

        internal static void Arm(EnemyAI enemy, string reason)
        {
            if (enemy == null || string.IsNullOrEmpty(reason)) return;
            rearms[enemy.GetInstanceID()] = VoicePolicy.RetrySeconds(reason);
        }

        static void HoldOff(EnemyAI enemy, string reason)
        {
            if (enemy == null || string.IsNullOrEmpty(reason)) return;
            Arm(enemy, reason);
            VoiceSlot slot = voiceSlots.GetValue(enemy, delegate(EnemyAI key) { return new VoiceSlot(); });
            slot.NextAttempt = Time.time + VoicePolicy.RetrySeconds(reason);
            VoicePolicy.Speech.Deny(enemy.GetType().Name, reason);
        }

        internal static float TakeRearm(EnemyAI enemy)
        {
            if (enemy == null) return 0f;
            float value;
            int id = enemy.GetInstanceID();
            if (!rearms.TryGetValue(id, out value)) return 0f;
            rearms.Remove(id);
            return value;
        }

        static void NoteSuccess(EnemyAI enemy)
        {
            bool sameActor = enemy == null || pendingActor == 0 || enemy.GetInstanceID() == pendingActor;
            if (pendingBroadcast != null && pendingOp == CurrentPlaybackOp && pendingEpoch == VoiceLibrary.SharedEpoch && sameActor && VoiceLibrary.BroadcastReady != null)
                VoiceLibrary.BroadcastReady(pendingBroadcast);
            pendingBroadcast = null;
            pendingOp = 0;
            pendingActor = 0;
            if (enemy != null)
            {
                rearms.Remove(enemy.GetInstanceID());
            }
        }

        static void NotePlay(VoicePolicy.VoicePlayback.Plan plan)
        {
            if (log == null) return;
            log.LogInfo(VoicePolicy.VoicePlayback.Line(plan, "voice-" + voiceOp.ToString()));
        }


        private static AudioSource SharedSource(MaskedPlayerEnemy mimic)
        {
            Emitter emitter = emitters.GetValue(mimic, delegate(EnemyAI key) { return new Emitter(); });
            if (emitter.Source == null)
            {
                GameObject child = new GameObject("CEGA Creature Voice");
                child.transform.SetParent(mimic.transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                ConfigureEmitter(source);
                emitter.Source = source;
            }
            ConfigureEmitter(emitter.Source);
            return emitter.Source;
        }

        private static int MimicOwner(AudioSource source)
        {
            if (source == null) return 0;
            Transform cursor = source.transform;
            while (cursor != null)
            {
                MaskedPlayerEnemy mimic = cursor.GetComponent<MaskedPlayerEnemy>();
                if (mimic != null) return mimic.GetInstanceID();
                cursor = cursor.parent;
            }
            return source.GetInstanceID();
        }

        private static string SpeakerOf(AudioClip clip)
        {
            string localName = "";
            StartOfRound round = StartOfRound.Instance;
            if (round != null && round.voiceChatModule != null && round.voiceChatModule.LocalPlayerName != null)
                localName = round.voiceChatModule.LocalPlayerName;
            return VoiceLibrary.PeerForRecording(clip == null ? null : clip.name, VoiceLibrary.LocalPeer, localName);
        }

        static bool LegacyNormalize()
        {
            return playbackMode != null && playbackMode.Value == "LegacyNormalize" && normalizeRecordings != null && normalizeRecordings.Value;
        }

        static readonly Dictionary<int, float> peaks = new Dictionary<int, float>();
        sealed class HeardSample
        {
            public float Peak;
            public float Rms;
            public string Activity;
        }
        static readonly Dictionary<int, HeardSample> heard = new Dictionary<int, HeardSample>();

        static bool TryActivity(AudioClip clip, out float peak, out float rms, out float activeSeconds, out string activity)
        {
            peak = 0f;
            rms = 0f;
            activeSeconds = 0f;
            activity = "invalid";
            if (clip == null || clip.loadState != AudioDataLoadState.Loaded || clip.samples <= 0 || clip.channels < 1 || clip.frequency < 8000) return false;
            int id = clip.GetInstanceID();
            HeardSample cached;
            if (heard.TryGetValue(id, out cached))
            {
                peak = cached.Peak;
                rms = cached.Rms;
                activity = cached.Activity;
                activeSeconds = clip.samples / (float)clip.frequency;
                return activity != "invalid";
            }
            float[] data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) return false;
            VoicePolicy.VoicePlayback.Analyze(data, clip.channels, clip.frequency, out peak, out rms, out activity);
            activeSeconds = clip.samples / (float)clip.frequency;
            peaks[id] = peak;
            if (heard.Count >= 32)
            {
                heard.Clear();
                peaks.Clear();
            }
            heard[id] = new HeardSample { Peak = peak, Rms = rms, Activity = activity };
            return activity != "invalid";
        }

        static bool TryPeak(AudioClip clip, out float peak)
        {
            peak = 0f;
            if (clip == null) return false;
            int id = clip.GetInstanceID();
            if (peaks.TryGetValue(id, out peak)) return true;
            if (clip.loadState != AudioDataLoadState.Loaded || clip.samples <= 0 || clip.channels < 1) return false;
            float[] block = new float[Math.Min(clip.samples, 1024) * clip.channels];
            for (int offset = 0; offset < clip.samples; offset += 1024)
            {
                if (!clip.GetData(block, offset)) return false;
                int count = Math.Min(1024, clip.samples - offset) * clip.channels;
                for (int index = 0; index < count; index++)
                {
                    float value = block[index];
                    if (float.IsNaN(value) || float.IsInfinity(value)) return false;
                    float abs = value < 0f ? -value : value;
                    if (abs > peak) peak = abs;
                }
            }
            if (peaks.Count > 64) peaks.Clear();
            peaks[id] = peak;
            return true;
        }

        private static float RecordingGain(AudioClip clip)
        {
            // Scan the recorded PCM once before playback. Do not alter the clip or its lifetime.
            if (clip == null || clip.loadType != AudioClipLoadType.DecompressOnLoad ||
                clip.loadState != AudioDataLoadState.Loaded || clip.channels < 1 || clip.channels > 2 ||
                clip.samples <= 0 || clip.samples > 20L * clip.frequency) return 1f;

            const int blockFrames = 1024;
            float[] samples = new float[Math.Min(clip.samples, blockFrames) * clip.channels];
            double speechEnergy = 0;
            int speechSamples = 0;
            float peak = 0f;
            for (int offset = 0; offset < clip.samples; offset += blockFrames)
            {
                if (!clip.GetData(samples, offset)) return 1f;
                int count = Math.Min(blockFrames, clip.samples - offset) * clip.channels;
                double energy = 0;
                for (int index = 0; index < count; index++)
                {
                    float value = samples[index];
                    energy += value * value;
                    peak = Math.Max(peak, Math.Abs(value));
                }
                // Ignore blocks quieter than -40 dBFS so pauses don't drive the gain up.
                if (energy < count * 0.0001) continue;
                speechEnergy += energy;
                speechSamples += count;
            }
            if (speechSamples == 0 || float.IsNaN(peak)) return 1f;
            double rms = Math.Sqrt(speechEnergy / speechSamples);
            double gain = Math.Max(0.2, Math.Min(2.0, TargetRms / (ReferenceVolume * rms)));
            return (float)Math.Min(gain, PeakLimit / (ReferenceVolume * peak));
        }

        private static void HideMaskVisuals(MaskedPlayerEnemy __instance)
        {
            if (!hideMasks.Value || __instance == null) return;
            MaskVisuals visuals = masks.GetValue(__instance, delegate(MaskedPlayerEnemy enemy)
            {
                MaskVisuals result = new MaskVisuals();
                if (enemy.maskTypes != null) foreach (GameObject mask in enemy.maskTypes)
                    if (mask != null) result.Renderers.AddRange(mask.GetComponentsInChildren<Renderer>(true));
                return result;
            });
            foreach (Renderer renderer in visuals.Renderers) if (renderer != null && renderer.enabled) renderer.enabled = false;
            if (__instance.maskEyesGlow != null) foreach (MeshRenderer eye in __instance.maskEyesGlow) if (eye != null) eye.enabled = false;
            if (__instance.maskEyesGlowLight != null) __instance.maskEyesGlowLight.enabled = false;
        }
    }
}
