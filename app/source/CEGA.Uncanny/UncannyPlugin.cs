using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CEGACompany
{
    [BepInPlugin("cega.company.uncanny", "CEGA Uncanny", "1.0.9")]
    [BepInDependency("thej01.lc.FearOverhauled", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.insanitymod.lethalcompany", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Jordo.NeedyCats", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("cega.company.mimicbalance", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class UncannyPlugin : BaseUnityPlugin
    {
        const string BaitChannel = "CEGA.Bait.v2";

        ConfigEntry<bool> horrorEnabled;
        ConfigEntry<float> insanityGrowthMultiplier;
        ConfigEntry<bool> horrorAudio;
        ConfigEntry<bool> horrorVisual;
        ConfigEntry<bool> allowShip;
        ConfigEntry<bool> baitEnabled;
        ConfigEntry<bool> maskedBait;
        ConfigEntry<bool> brackenBait;
        ConfigEntry<bool> otherBait;
        ConfigEntry<bool> itemBait;
        ConfigEntry<bool> memoryEnabled;
        ConfigEntry<bool> routeSteering;
        Harmony harmony;
        AudioSource[] voices;
        readonly AudioClip[][] horrorClips = new AudioClip[5][];
        readonly int[] lastHorrorClip = new int[] { -1, -1, -1, -1, -1 };
        bool[] leasePlaying;
        bool[] leasePresent;
        GameObject rig;
        PhantomVisual phantom;

        AudioLeaseBook leases;
        int audioGeneration;
        MoodBind fearBind = new MoodBind();
        int[] baitMarks;
        float[] baitMarkUntil;
        Camera borrowedLocal;



        int phantomKind = -1;
        float phantomUntil;
        float phantomBorn;
        float nextTick;
        float nextHorror;
        float nextHorrorRetry;
        float scheduledGap;
        bool gapArmed;
        readonly int[] recentEffect = new int[] { -1, -1, -1 };
        readonly float[] effectAt = new float[HorrorEvents.Count];
        readonly float[] effectSince = new float[HorrorEvents.Count];
        int horrorFailures;
        float landedAt = -1f;
        float baitUntil;
        int baitActor;
        float lastLobbyBait = -100f;
        int baitEvents;
        int roll = 1;
        bool wasLanded;
        bool catsLooked;
        float nextCatLook;
        int baitCursor;
        int lastBaitEvent;
        readonly int[] recentBait = new int[8];
        int recentBaitCount;
        float nextBaitEval;
        bool doorLooked;
        bool dropLooked;
        bool stepLooked;
        float nextStepLook;
        float nextDoorLook;
        float nextDropLook;
        bool loggedAdapter;
        bool loggedRead;
        float catLoudness = 0.5f;
        AudioClip meowClip;
        AudioClip alarmClip;
        AudioClip stepClip;
        AudioClip crowbarClip;
        int pulseLeft;
        float nextPulseAt;
        float pulseGap;
        AudioSource pulseSource;
        AudioClip pulseClip;
        float seriesVolume;
        Vector3 runOrigin;
        Vector3 runEnd;
        AudioClip[] stepClips;
        int stepGeneration = -1;
        int stepProbes;
        string stepsReason = "round_unavailable";
        int horrorOp;
        int lastFearStage = -1;
        int lastInsanityStage = -1;
        bool missingAssetsNoted;
        readonly StressAccumulator stress = new StressAccumulator();
        ConfigEntry<bool> stressEnabled;
        ConfigEntry<float> stressGain, stressShock, stressHold, stressStrength, stressInside, stressTeam, stressDay, stressNight, stressShip;
        float nextStressPoll, stressPeak, stressSum, stressWindowPeak, stressWindowStart;
        int stressSamples, stressWindowShocks;
        bool stressPeakValid, stressChase, stressDamage;
        float stressBaseGap;
        FieldInfo dayFractionField = typeof(TimeOfDay).GetField("normalizedTimeOfDay", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        float nextStressReport;
        readonly StepSeries series = new StepSeries();
        static FieldInfo catalogField;
        static FieldInfo surfaceClipsField;
        static FieldInfo surfaceField;
        static FieldInfo breathField;
        Renderer[] playerMesh;
        Renderer[] enemyMesh;
        Renderer[] itemMesh;
        float nextMeshLook;
        AudioClip doorClip;
        AudioClip doorCloseClip;
        AudioClip dropClip;
        AudioClip pickupClip;
        float lastBaboonBait = -1000f;
        float nextBaitAssetRefresh;
        ConfigEntry<int> baitCategories;
        readonly int[] baitWeights = new int[15];
        AudioClip flashClip;
        AudioClip radioClip;
        AudioClip ladderClip;
        AudioClip breathClip;
        readonly Transform[] cats = new Transform[8];
        int catCount;
        readonly BaitSlot[] baitSlots = new BaitSlot[32];
        readonly MemoryBook book = new MemoryBook();
        MemoryRoster roster;
        long memoryOperation;
        float nextMemoryPose;
        long memoryWindow;
        float nextMemoryWindow;
        ulong eventDonor;
        long eventRevision;
        int eventActor;
        readonly ulong[] liveDonors = new ulong[MimicMemory.MaxPlayers];
        readonly ulong[] heldDonors = new ulong[MimicMemory.MaxPlayers];
        readonly ulong[] usedDonors = new ulong[MimicMemory.MaxPlayers];
        readonly int[] donorInstance = new int[MimicMemory.MaxPlayers];
        readonly ulong[] donorSession = new ulong[MimicMemory.MaxPlayers];
        readonly int[] eligible = new int[HorrorEvents.Count];
        readonly byte[] packet = new byte[BaitWire.Size];
        CustomMessagingManager handled;
        MethodInfo insanityValue;
        readonly MoodSampler mood = new MoodSampler();
        readonly string[] moodLines = new string[24];
        int roundGeneration;
        float nextReportLook;
        FieldInfo reportsMood;
        bool reportsFound;
        float nextMimicNote;
        float nextMoodLook;
        AudioSource pendingSource;
        EnemyAI pendingEnemy;
        AudioClip pendingClip;
        float pendingAt;
        MaskedPlayerEnemy pausedMimic;
        float pauseUntil;
        ulong memoryOwner;
        MemoryAct activeMemory;
        long activeOperation;
        bool memoryChanged;
        Vector3 memoryDestination;
        static readonly FieldInfo crouchField = AccessTools.Field(typeof(MaskedPlayerEnemy), "crouching");
        static readonly FieldInfo focusField = AccessTools.Field(typeof(MaskedPlayerEnemy), "focusOnPosition");
        static readonly FieldInfo lookTimerField = AccessTools.Field(typeof(MaskedPlayerEnemy), "lookAtPositionTimer");
        static bool Crouching(MaskedPlayerEnemy m) { return crouchField != null && (bool)crouchField.GetValue(m); }
        static Vector3 Focus(MaskedPlayerEnemy m) { return focusField == null ? Vector3.zero : (Vector3)focusField.GetValue(m); }
        static float LookTimer(MaskedPlayerEnemy m) { return lookTimerField == null ? 0f : (float)lookTimerField.GetValue(m); }
        NavMeshPath memoryBaseline;
        readonly NavMeshPath memoryPath = new NavMeshPath();
        MethodInfo sceneRunning;
        Func<MaskedPlayerEnemy, long, ulong, Action, bool> acquireMemory;
        Func<MaskedPlayerEnemy, long, ulong, bool> ownsMemory;
        Action<MaskedPlayerEnemy, long, ulong> releaseMemory;
        bool sceneLooked;
        readonly object[] sceneArgs = new object[1];
        static UncannyPlugin current;

        struct BaitSlot
        {
            public ulong Id;
            public float Last;
            public int Used;
            public int Meows;
            public bool Live;
        }

        void Awake()
        {
            current = this;
            roster = new MemoryRoster(book, MemoryStatus);
            MimicMemory.PosesReady = true;
            stressEnabled = Config.Bind("Stress", "Enabled", true, "Use residual stress for pacing; false restores legacy fear pacing.");
            stressGain = Config.Bind("Stress", "Gain", 1f, "Continuous fear gain multiplier.");
            stressShock = Config.Bind("Stress", "ShockScale", 1f, "Shock gain multiplier.");
            stressHold = Config.Bind("Stress", "RecoveryHoldSeconds", 20f, "Recovery delay after threat.");
            stressStrength = Config.Bind("Stress", "PacingStrength", 0.3f, "Maximum fractional interval reduction, capped at 0.5.");
            stressInside = Config.Bind("Stress", "InsideRecovery", 0.0025f, "Normalized recovery per second. One shock fades after about a minute of calm inside.");
            stressTeam = Config.Bind("Stress", "TeamRecovery", 0.0015f, "Normalized recovery per second.");
            stressDay = Config.Bind("Stress", "DayRecovery", 0.004f, "Normalized recovery per second.");
            stressNight = Config.Bind("Stress", "NightRecovery", 0.001f, "Normalized recovery per second.");
            stressShip = Config.Bind("Stress", "ShipRecovery", 0.006f, "Normalized recovery per second.");
            insanityGrowthMultiplier = Config.Bind("Insanity", "GrowthMultiplier", 1f,
                new ConfigDescription("Multiplier for positive AddInsanity amounts only; 1 restores original behavior.", new AcceptableValueRange<float>(1f, 2f)));
            horrorEnabled = Config.Bind("Horror", "Enabled", true, "Personal hallucinations for the local player.");
            horrorAudio = Config.Bind("Horror", "Audio", true, "False sounds heard only by the local player.");
            horrorVisual = Config.Bind("Horror", "Visual", true, "Local silhouettes and phantom props.");
            crewSequenceEnabled = Config.Bind("Horror", "CrewSequence", true, "Link footsteps, a recorded teammate voice and a local silhouette when a crew recording is available.");
            allowShip = Config.Bind("Horror", "AllowOnShip", false, "Hallucinations on the ship. Off by default.");
            baitEnabled = Config.Bind("Bait", "Enabled", true, "Physical bait sounds from Masked and Bracken.");
            maskedBait = Config.Bind("Bait", "Masked", true, "Masked may use bait sounds.");
            brackenBait = Config.Bind("Bait", "Bracken", true, "Bracken may meow.");
            otherBait = Config.Bind("Bait", "OtherEnemies", false, "Other enemies stay off until they are tested.");
            baitCategories = Config.Bind("Bait", "CategoryMask", 32767, "Enabled bait categories as a bit mask.");
            string[] weights = Config.Bind("Bait", "CategoryWeights", "1,1,1,1,1,1,1,1,1,1,1,1,1,1,1", "Weights in BaitCategory bit order. Values range from 0 to 100.").Value.Split(',');
            for (int i = 0; i < baitWeights.Length; i++)
            {
                int weight;
                baitWeights[i] = i < weights.Length && int.TryParse(weights[i], out weight) ? Math.Max(0, Math.Min(100, weight)) : 1;
            }
            itemBait = Config.Bind("Bait", "ItemSounds", false, "Item and equipment bait. Off until that pass is tested.");
            memoryEnabled = Config.Bind("Memory", "Enabled", true, "Remember how the copied player moved during this session.");
            routeSteering = Config.Bind("Memory", "ApplyRoutes", false, "Allow steering toward stored route points. Off uses only a short observed movement direction.");
            BuildRig();
            BuildHorrorSounds();
            harmony = new Harmony("cega.company.uncanny");
            try
            {
                MethodInfo damage = AccessTools.Method(typeof(PlayerControllerB), "DamagePlayer");
                if (damage != null) harmony.Patch(damage, postfix: new HarmonyMethod(typeof(UncannyPlugin), "NotedDamage"));
                MethodInfo floor = AccessTools.Method(typeof(RoundManager), "GenerateNewFloor");
                if (floor != null) harmony.Patch(floor, prefix: new HarmonyMethod(typeof(UncannyPlugin), "FloorChanged"));
            }
            catch (Exception ex)
            {
                UncannyStats.AdapterErrors++;
                Logger.LogError("Uncanny hooks were not installed: " + ex.Message);
            }
            InstallInsanityGrowthHook();
            Logger.LogInfo("Uncanny hallucinations, bait, and mimic memory are ready.");
        }

        void InstallInsanityGrowthHook()
        {
            try
            {
                Type manager = AccessTools.TypeByName("InsanityMod.Managers.InsanityManager");
                MethodInfo writer = manager == null ? null : AccessTools.Method(manager, "AddInsanity", new Type[] { typeof(float) });
                if (writer == null || writer.ReturnType != typeof(void))
                {
                    Logger.LogWarning("CEGA outcome: Insanity.GrowthHook stage=unavailable reason=signature_mismatch");
                    return;
                }
                harmony.Patch(writer, prefix: new HarmonyMethod(typeof(UncannyPlugin), "ScaleInsanityGrowth"));
                Logger.LogInfo("CEGA outcome: Insanity.GrowthHook stage=installed multiplier=" + insanityGrowthMultiplier.Value);
            }
            catch (Exception ex)
            {
                Logger.LogWarning("CEGA outcome: Insanity.GrowthHook stage=failed reason=" + ex.GetType().Name);
            }
        }

        static void ScaleInsanityGrowth(ref float __0)
        {
            UncannyPlugin plugin = current;
            if (plugin == null || plugin.insanityGrowthMultiplier == null) return;
            __0 = InsanityGrowth.Scale(__0, plugin.insanityGrowthMultiplier.Value);
        }

        void OnDestroy()
        {
            mood.SetConsent(false);
            if (current == this) current = null;
            StopLocal(true);
            CancelMemory();
            if (handled != null)
            {
                try { handled.UnregisterNamedMessageHandler(BaitChannel); }
                catch (Exception) { }
                handled = null;
            }
            if (harmony != null) harmony.UnpatchSelf();
            ReleasePulses();
            ClearPhantom();


            if (rig != null) Destroy(rig);
            foreach (AudioClip[] group in horrorClips) if (group != null) foreach (AudioClip clip in group) if (clip != null) Destroy(clip);
        }

        void ReleasePulses()
        {
            pulseLeft = 0;
            pulseSource = null;
            pulseClip = null;
            if (series.Open)
            {
                series.Open = false;
                series.Outcome = "cancelled";
            }
        }

        int borrowedAdded;

        void ApplyBorrow(Camera local, int layer)
        {
            RestoreBorrow();
            if (local == null) return;
            int bit = 1 << layer;
            if ((local.cullingMask & bit) != 0) return;
            borrowedLocal = local;
            borrowedAdded = bit;
            local.cullingMask |= bit;
        }

        void RestoreBorrow()
        {
            if (borrowedLocal != null && borrowedAdded != 0) borrowedLocal.cullingMask &= ~borrowedAdded;
            borrowedLocal = null;
            borrowedAdded = 0;


        }

        void ClearPhantom()
        {
            if (phantom != null) phantom.Dispose();
            phantom = null;
            RestoreBorrow();
            phantomKind = -1;
            UncannyStats.Phantoms = 0;
        }

        void Update()
        {
            long realMs = (long)(Time.realtimeSinceStartup * 1000f);
            bool roundEnded = ObserveRound(Time.time);
            PollStress(Time.realtimeSinceStartup);
            bool report = ReportMood(Time.realtimeSinceStartup);
            mood.SetConsent(report);
            if (!report)
            {
                stressSamples = 0; stressSum = 0f; stressWindowPeak = stressWindowStart = stress.Value;
                stressWindowShocks = stress.Shocks;
                nextStressReport = Time.realtimeSinceStartup + 15f;
            }
            if (MoodSampler.ShouldRead(horrorEnabled.Value, report) || roundEnded)
                PublishSample(realMs, StartOfRound.Instance, StartOfRound.Instance == null ? null : StartOfRound.Instance.localPlayerController, report, roundEnded);
            bool horror = horrorEnabled.Value;
            bool bait = baitEnabled.Value;
            bool memory = memoryEnabled.Value;
            if (!memory) { CancelMemory(); if (roster != null) roster.Clear(); }
            if (!horror)
            {
                CancelCrewSequence("disabled");
                ReleasePulses();
                if (leases != null) leases.Cancel(false);
            }
            if (!bait)
            {
                pendingSource = null;
                pendingClip = null;
                pendingEnemy = null;
                if (leases != null) leases.CancelShared();
            }
            if (!horror && !bait && !memory)
            {
                if (leases != null) leases.Cancel(true);
                ClearPhantom();
                return;
            }
            float now = Time.time;
            PlayerControllerB pulsePlayer = StartOfRound.Instance == null ? null : StartOfRound.Instance.localPlayerController;
            bool pulseAlive = horror && pulsePlayer != null && pulsePlayer.isPlayerControlled && !pulsePlayer.isPlayerDead;
            if (series.Open)
            {
                AudioClip nextClip = ClipForPulse();
                string gate = series.Gate(now, audioGeneration, pulseAlive, pulseSource != null && pulseSource.enabled, nextClip != null);
                if (gate == "due")
                {
                    try
                    {
                        if (series.Effect == HorrorEvents.Run)
                            pulseSource.transform.position = Vector3.Lerp(runOrigin, runEnd, (float)series.Actual / Math.Max(1, series.Planned - 1));
                        Play(pulseSource, nextClip, seriesVolume, false);
                        series.NotePlayback(true, now);
                        int slot = VoiceSlot(pulseSource);
                        if (leases != null) leases.NotePlay(slot, audioGeneration);
                    }
                    catch (Exception)
                    {
                        series.NotePlayback(false, now);
                    }
                }
                if (!series.Open)
                {
                    Logger.LogInfo("CEGA outcome: Horror.Ended op=horror-r" + audioGeneration.ToString() + "-" + horrorOp.ToString() + " stage=ended reason=" + series.Outcome + " effect=" + HorrorEvents.EffectName(series.Effect) + " sourceKind=" + HorrorEvents.SourceKind(series.Effect) + " plannedPulses=" + series.Planned.ToString() + " actualPulses=" + series.Actual.ToString());
                    ReleasePulses();
                }
            }
            else if (pulseLeft > 0 && pulseSource != null && now >= nextPulseAt)
            {
                int slot = VoiceSlot(pulseSource);
                try
                {
                    Play(pulseSource, pulseClip, 0.35f, false);
                    if (leases != null) leases.NotePlay(slot, audioGeneration);
                    pulseLeft--;
                    nextPulseAt = now + pulseGap;
                }
                catch (Exception)
                {
                    ReleasePulses();
                }
            }
            if (pendingSource != null && now >= pendingAt)
            {
                int pendingSlot = VoiceSlot(pendingSource);
                if (leases != null && leases.NotePlay(pendingSlot, audioGeneration))
                {
                    if (pendingEnemy != null) pendingSource.transform.position = pendingEnemy.transform.position;
                    Play(pendingSource, pendingClip, catLoudness, true);
                    Logger.LogInfo("CEGA outcome: Uncanny.BaitPlayStarted op=bait-pulse stage=started pulses=" + leases.Actual[pendingSlot].ToString());
                }
                pendingSource = null;
                pendingClip = null;
                pendingEnemy = null;
            }
            if (leases != null && voices != null && leasePlaying != null && leasePresent != null && leasePlaying.Length == voices.Length)
            {
                for (int i = 0; i < voices.Length; i++)
                {
                    leasePresent[i] = voices[i] != null;
                    leasePlaying[i] = leasePresent[i] && voices[i].isPlaying;
                }
                AudioLeaseBook.ServiceResult serviced = leases.Service(now, leasePlaying, leasePresent);
                if (serviced.Completed > 0 || serviced.Expired > 0 || serviced.Cancelled > 0)
                {
                    int playing = 0;
                    int missing = 0;
                    int disabled = 0;
                    int ready = 0;
                    int available = 0;
                    for (int i = 0; i < voices.Length; i++)
                    {
                        if (voices[i] == null) { missing++; continue; }
                        bool on = voices[i].enabled && voices[i].gameObject.activeInHierarchy;
                        if (voices[i].isPlaying) playing++;
                        if (!on) disabled++;
                        if (on) ready++;
                        if (on && !voices[i].isPlaying && (leases == null || !leases.Held(i))) available++;
                    }
                    int pending = pendingSource != null ? 1 : 0;
                    int present = voices.Length - missing;
                    Logger.LogInfo("CEGA outcome: Horror.Started op=horror-lease stage=done plannedPulses=" + serviced.Planned.ToString() + " actualPulses=" + serviced.Actual.ToString() + " completed=" + serviced.Completed.ToString() + " cancelled=" + serviced.Cancelled.ToString() + " expired=" + serviced.Expired.ToString() + " poolCapacity=" + voices.Length.ToString() + " held=" + serviced.Held.ToString() + " free=" + serviced.Free.ToString() + " physicalPresent=" + present.ToString() + " physicalReady=" + ready.ToString() + " physicalAvailable=" + available.ToString() + " physical=" + present.ToString() + " playing=" + playing.ToString() + " missing=" + missing.ToString() + " disabled=" + disabled.ToString() + " poolPending=" + pending.ToString());
                }
            }
            ExpirePhantom(now);
            if (now < nextTick) return;
            float started = Time.realtimeSinceStartup;
            nextTick = now + 0.5f;
            try { Tick(now, horror, bait, memory); }
            catch (Exception ex)
            {
                CancelMemory();
                UncannyStats.AdapterErrors++;
                if (!loggedAdapter)
                {
                    loggedAdapter = true;
                    Logger.LogError("Uncanny tick failed: " + ex.Message);
                }
            }
            UncannyStats.SchedulerMs = (Time.realtimeSinceStartup - started) * 1000f;
            UncannyStats.Profiles = book.Used;
        }

        bool ObserveRound(float now)
        {
            StartOfRound round = StartOfRound.Instance;
            bool landed = round != null && round.shipHasLanded;
            bool ended = !landed && wasLanded;
            if (landed && !wasLanded)
            {
                lastBaboonBait = -1000f;
                landedAt = now;
                for (int i = 0; i < baitSlots.Length; i++) baitSlots[i].Live = false;
                catCount = 0;
                roundGeneration++;
                stress.Reset();
            }
            if (ended)
            {
                stress.Reset();
                CancelMemory();
                if (roster != null) roster.Clear();
                audioGeneration++;
                if (leases != null) leases.CancelStale(audioGeneration);
                StopLocal(true);
            }
            wasLanded = landed;
            return ended;
        }

        void Tick(float now, bool horror, bool bait, bool memory)
        {
            StartOfRound round = StartOfRound.Instance;
            PlayerControllerB local = round == null ? null : round.localPlayerController;
            if (local == null || local.isPlayerDead || !local.isPlayerControlled)
            {
                StopLocal(false);
                if (local == null && roster != null) roster.Clear();
            }
            EnsureHandler();
            CacheCats();
            if (horror && local != null && !local.isPlayerDead)
            {
                AdvanceCrewSequence(now, round, local);
                if (!crewPlan.Active) ConsiderHorror(now, round, local);
            }
            if (!memory) { CancelMemory(); if (roster != null) roster.Clear(); }
            if (!bait && !memory) return;
            if (round == null || !RoundManager.Instance || !RoundManager.Instance.IsServer) { CancelMemory(); return; }
            if (memory) SamplePlayers(now, round);
            if (bait) ConsiderBait(now, round);
            if (memory) ConsiderMemory(now);
        }

        void ConsiderHorror(float now, StartOfRound round, PlayerControllerB local)
        {
            if (local == null) return;
            if (!mood.HasLatest) PublishSample((long)(Time.realtimeSinceStartup * 1000f), round, local, ReportMood(now), false);
            if (stressEnabled.Value && gapArmed && stressBaseGap > 0f)
                scheduledGap = StressAccumulator.Gap(stressBaseGap, stress.Value, stressStrength.Value);
            HorrorMoment moment = BuildMoment(now, round, local);
            HorrorGateReason gate = HorrorGates.Evaluate(moment);
            HorrorScale.MoodReading insanity = mood.InsanityReading;
            bool open = MoodPolicy.HallucinationsOpen(insanity.Valid, insanity.Normalized);
            string gateReason = gate.ToString();
            if (gate == HorrorGateReason.Allowed && !insanity.Valid) gateReason = "source_unavailable";
            else if (gate == HorrorGateReason.Allowed && !open) gateReason = "below_threshold";
            else if (gate == HorrorGateReason.Allowed && (now < nextHorrorRetry || (gapArmed && now - nextHorror < scheduledGap))) gateReason = "cooldown";
            mood.AddGate(gateReason, 0f);
            if (gate != HorrorGateReason.Allowed)
            {
                UncannyStats.RecordGate(gate);
                return;
            }
            if (!insanity.Valid) return;
            if (!open) { UncannyStats.RecordGate(HorrorGateReason.NoIntensity); return; }
            if (now < nextHorrorRetry || (gapArmed && now - nextHorror < scheduledGap))
            {
                UncannyStats.SkipInterval++;
                return;
            }
            UncannyStats.Planned++;
            RefreshAudio();
            RefreshVisuals();
            bool[] ready = ReadyMask();
            for (int i = 0; i < effectSince.Length; i++) effectSince[i] = effectAt[i] <= 0f ? 100000f : now - effectAt[i];
            int id = MoodPolicy.PickWeighted(insanity.Normalized, NextRoll(), horrorAudio.Value, horrorVisual.Value, eligible, ready, recentEffect, effectSince, false);
            PlayerControllerB sequenceSpeaker = null;
            if (crewSequenceEnabled.Value && horrorAudio.Value && horrorVisual.Value && !moment.OnShip &&
                insanity.Normalized >= 0.45f && now >= nextCrewSequenceAt && !series.Open &&
                ready[HorrorEvents.Footsteps] && effectSince[HorrorEvents.Footsteps] >= 25f &&
                NextRoll() % 3 == 0)
            {
                sequenceSpeaker = FindCrewSpeaker(round, local);
                if (sequenceSpeaker != null) id = HorrorEvents.Footsteps;
            }
            if (id < 0)
            {
                nextHorrorRetry = now + HorrorEvents.FailureWait(1);
                mood.AddGate("no_candidate", 0f);
                Logger.LogInfo("CEGA outcome: Horror.Rejected op=horror-none stage=skipped reason=no_candidate");
                return;
            }
            if (!PlayHorror(id, local))
            {
                horrorFailures++;
                nextHorrorRetry = now + HorrorEvents.FailureWait(horrorFailures);
                mood.AddGate("executor_unavailable", 0f);
                return;
            }
            horrorFailures = 0;
            if (sequenceSpeaker != null)
            {
                crewSpeaker = sequenceSpeaker;
                crewPlan.Begin(now);
                nextCrewSequenceAt = now + 120f;
                Logger.LogInfo("CEGA outcome: Horror.Started op=crew-sequence stage=steps reason=sequence");
            }
            nextHorror = now;
            effectAt[id] = now;
            recentEffect[2] = recentEffect[1];
            recentEffect[1] = recentEffect[0];
            recentEffect[0] = id;
            HorrorScale.MoodReading fear = mood.FearReading;
            if (fear.Valid)
            {
                int fearStage = MoodPolicy.NextFear(lastFearStage < 0 ? 0 : lastFearStage, fear.Normalized);
                if (lastFearStage >= 0 && fearStage != lastFearStage)
                    Logger.LogInfo("CEGA outcome: Fear.StateChanged op=fear-stage stage=changed reason=threshold previousState=" + lastFearStage.ToString() + " currentState=" + fearStage.ToString());
                lastFearStage = fearStage;
            }
            int insanityStage = MoodPolicy.Stage(insanity.Normalized);
            if (lastInsanityStage >= 0 && insanityStage != lastInsanityStage)
                Logger.LogInfo("CEGA outcome: Insanity.StageChanged op=insanity-stage stage=changed reason=threshold previousState=" + lastInsanityStage.ToString() + " currentState=" + insanityStage.ToString() + " policyVersion=" + MoodPolicy.Version);
            lastInsanityStage = insanityStage;
            if (!missingAssetsNoted && insanity.Normalized >= 0.45f)
            {
                missingAssetsNoted = true;
                bool girlLaugh = HorrorReady(0);
                Logger.LogInfo("CEGA outcome: Horror.Rejected op=horror-asset stage=asset reason=" + AssetAvailability.Category("GirlLaugh", girlLaugh) + " effect=GirlLaugh sourceKind=girl_laugh");
                Logger.LogInfo("CEGA outcome: Horror.Rejected op=horror-asset stage=asset reason=" + AssetAvailability.Category("PossessedLaugh", HorrorReady(1)) + " effect=PossessedLaugh sourceKind=possessed_laugh");
                Logger.LogInfo("CEGA outcome: Horror.Rejected op=horror-asset stage=asset reason=" + SequencePlan.Start("S02", girlLaugh, insanity.Normalized) + " effect=Sequence sourceKind=girl_laugh");
            }
            float unit = (NextRoll() % 1024) / 1023f;
            // Insanity unlocks effects; residual Stress alone modulates pacing.
            stressBaseGap = MoodPolicy.SampleGap(insanity.Normalized, unit);
            scheduledGap = stressEnabled.Value ? StressAccumulator.Gap(stressBaseGap, stress.Value, stressStrength.Value)
                : MoodPolicy.AdjustedGap(stressBaseGap, fear.Valid, fear.Normalized);
            gapArmed = true;
            UncannyStats.Played++;
            mood.AddGate("started", 0f);
        }

        bool PlayHorror(int id, PlayerControllerB local)
        {
            bool visual = HorrorEvents.Visual(id);
            Vector3 spot = local.transform.position - local.transform.forward * 6f + Vector3.up;
            if (visual)
            {
                Camera view = local.gameplayCamera;
                if (view == null || !view.isActiveAndEnabled) return false;
                Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
                float side = NextRoll() % 2 == 0 ? 1f : -1f;
                bool placed = TryPhantomSpot(view, forward, side, id, out spot)
                    || TryPhantomSpot(view, forward, -side, id, out spot);
                if (!placed)
                {
                    UncannyStats.NavFails++;
                    Logger.LogInfo("CEGA outcome: Uncanny.HallucinationRejected op=horror-" + id + " stage=failed reason=placement");
                    return false;
                }
                if (!ShowCopy(id, view, spot, HorrorEvents.Life(id, NextRoll()))) return false;
                Logger.LogInfo("CEGA outcome: Horror.Started op=horror-" + id + " stage=started reason=visual effect=" + HorrorEvents.EffectName(id) + " sourceKind=render_copy");
                return true;
            }
            AudioClip clip = ClipFor(id);
            if (clip == null)
            {
                UncannyStats.SkipClip++;
                Logger.LogInfo("CEGA outcome: Uncanny.HallucinationRejected op=horror-" + id.ToString() + " stage=failed reason=clip_missing");
                return false;
            }
            if (id == HorrorEvents.Meow && baitUntil > Time.time)
            {
                UncannyStats.SkipArbiter++;
                return false;
            }
            AudioSource source = FreeVoice();
            if (source == null) return false;
            source.transform.SetParent(rig.transform, false);
            source.transform.position = spot;
            source.maxDistance = 18f;
            float volume = id == HorrorEvents.Meow ? catLoudness : (id == HorrorEvents.Footsteps || id == HorrorEvents.Run || MoodPolicy.IsVoiceHorror(id) ? 0.35f + (id == HorrorEvents.Crying ? 0.30f : 0.40f) * ((NextRoll() % 1024) / 1023f) : 0.35f);
            if (id == HorrorEvents.Knocking) volume = 0.35f + 0.20f * ((NextRoll() % 1024) / 1023f);
            if (id == HorrorEvents.MetalScrape) volume = 0.25f + 0.20f * ((NextRoll() % 1024) / 1023f);
            int pulses = HorrorEvents.SequenceCount(id);
            int voiceSlot = VoiceSlot(source);
            if (pulses > 1 && series.Open) return false;
            if (leases == null || !leases.Reserve(voiceSlot, id + 1, audioGeneration, pulses, false)) return false;
            if (pulses > 1 && !series.Begin(id, audioGeneration, voiceSlot, source.enabled, clip != null, Time.time)) return false;
            try
            {
                if (id == HorrorEvents.Run)
                {
                    runOrigin = local.transform.position - local.transform.forward * 12f + Vector3.up;
                    runEnd = local.transform.position - local.transform.forward * 3f + Vector3.up;
                    source.transform.position = runOrigin;
                }
                if (id == HorrorEvents.Knocking)
                {
                    float pan = (NextRoll() % 2 == 0) ? -0.85f : 0.85f;
                    float pitch = 0.97f + 0.06f * ((NextRoll() % 1024) / 1023f);
                    PlaySpatial(source, clip, volume, false, 0f, pan, pitch);
                }
                else Play(source, clip, volume, false);
            }
            catch (Exception)
            {
                if (series.Open) { series.Open = false; series.Outcome = "failed"; }
                return false;
            }
            if (!leases.NotePlay(voiceSlot, audioGeneration)) return false;
            leases.Arm(voiceSlot, Time.time + 8f);
            if (pulses > 1)
            {
                series.NotePlayback(true, Time.time);
                pulseSource = source;
                seriesVolume = volume;
                pulseClip = clip;
                pulseLeft = 0;
            }
            horrorOp++;
            Logger.LogInfo("CEGA outcome: Horror.Started op=horror-r" + audioGeneration.ToString() + "-" + horrorOp.ToString() + " stage=started reason=audio effect=" + HorrorEvents.EffectName(id) + " sourceKind=" + HorrorEvents.SourceKind(id) + " plannedPulses=" + pulses.ToString() + " actualPulses=1");
            return true;
        }

        void ConsiderBait(float now, StartOfRound round)
        {
            RoundManager manager = RoundManager.Instance;
            if (manager.SpawnedEnemies == null || now < nextBaitEval) return;
            if (landedAt >= 0f && now - landedAt < 30f) return;
            nextBaitEval = now + 2f;
            EnsureBaitAssets(now);
            int count = manager.SpawnedEnemies.Count;
            int start = baitCursor;
            if (count > 0) baitCursor = (baitCursor + Math.Min(count, 8)) % count;
            for (int n = 0; n < Math.Min(count, 8); n++)
            {
                int i = (start + n) % count;
                EnemyAI enemy = manager.SpawnedEnemies[i];
                if (enemy == null) continue;
                BaitQuery query = new BaitQuery();
                query.Enabled = true;
                EnemyKind kind = KindOf(enemy);
                query.Offer = BaitRules.OfferFor(kind, maskedBait.Value, brackenBait.Value, otherBait.Value);
                query.Allowed = BaitCatalog.Categories(kind) & (BaitCategory)baitCategories.Value;
                query.UseCatalog = BaitCatalog.Categories(kind) != BaitCategory.None;
                query.Weights = baitWeights;
                query.SelectionRoll = NextRoll();
                query.Available = AvailableBait();
                if (!itemBait.Value) query.Available &= ~(BaitCategory.ItemInteraction | BaitCategory.ItemDrop | BaitCategory.ItemPickup);
                if (kind == EnemyKind.BaboonHawk && otherBait.Value && now - lastBaboonBait >= 60f)
                    query.Offer.Live = true;
                PlayerControllerB nearest;
                query.Distance = Nearest(enemy, out nearest);
                query.Now = now;
                if (enemy.isEnemyDead)
                {
                    ulong deadId = enemy.thisNetworkObject == null ? 0UL : enemy.thisNetworkObject.NetworkObjectId;
                    if (deadId != 0UL)
                    {
                        BaitSlot deadSlot = Slot(deadId);
                        deadSlot.Live = false;
                        Store(deadSlot);
                    }
                    continue;
                }
                BaitSlot slot = Slot(enemy.thisNetworkObject == null ? 0UL : enemy.thisNetworkObject.NetworkObjectId);
                query.LastOwn = slot.Last;
                query.LastLobby = lastLobbyBait;
                query.Active = baitUntil > now ? 1 : 0;
                query.UsedThisLanding = slot.Used;
                query.Attacking = enemy.targetPlayer != null && enemy.movingTowardsTargetPlayer;
                query.Stunned = enemy.stunNormalizedTimer > 0f || enemy.stunnedIndefinitely > 0;
                query.Dead = enemy.isEnemyDead;
                query.Special = enemy.inSpecialAnimation;
                query.VanillaBusy = Playing(enemy.creatureVoice);
                query.VoiceBusy = VoicePlaying(enemy);
                query.CatNearby = CatNear(enemy.transform.position);
                query.ConsecutiveMeows = slot.Meows;
                query.Roll = NextRoll();
                query.MeowReady = meowClip != null;
                query.AlarmReady = alarmClip != null;
                query.StepsReady = CacheStep(round);
                query.ItemsReady = dropClip != null;
                query.ItemsEnabled = itemBait.Value;
                BaitSound sound = BaitRules.Choose(query);
                if (sound == BaitSound.None) continue;
                if (!PlayBait(enemy, sound, now, baitEvents + 1)) continue;
                if (kind == EnemyKind.BaboonHawk) lastBaboonBait = now;
                slot.Last = now;
                slot.Used++;
                int meows = BaitRules.MeowCount(sound);
                slot.Meows = meows > 0 ? slot.Meows + meows : 0;
                Store(slot);
                lastLobbyBait = now;
                baitUntil = now + (sound == BaitSound.MeowDouble ? 2.5f : 1.5f);
                UncannyStats.Bait++;
                SendBait(round, enemy, sound);
                return;
            }
        }

        void EnsureBaitAssets(float now)
        {
            if (now < nextBaitAssetRefresh) return;
            nextBaitAssetRefresh = now + 30f;
            RefreshAudio();
        }

        BaitCategory AvailableBait()
        {
            BaitCategory result = BaitCategory.None;
            if (meowClip != null) result |= BaitCategory.CatSingle | BaitCategory.CatDouble;
            if (alarmClip != null) result |= BaitCategory.Alarm | BaitCategory.CatDistress;
            if (stepClip != null) result |= BaitCategory.Footsteps | BaitCategory.Running | BaitCategory.DistantFootsteps;
            if (dropClip != null) result |= BaitCategory.ItemInteraction | BaitCategory.ItemDrop;
            if (pickupClip != null) result |= BaitCategory.ItemPickup;
            if (doorClip != null) result |= BaitCategory.DoorOpen;
            if (doorCloseClip != null) result |= BaitCategory.DoorClose;
            if (crowbarClip != null) result |= BaitCategory.MetalImpact;
            if (flashClip != null) result |= BaitCategory.FlashlightClick;
            if (radioClip != null) result |= BaitCategory.RadioStatic;
            return result;
        }

        AudioClip BaitClip(BaitSound sound)
        {
            switch (sound)
            {
                case BaitSound.Footsteps:
                case BaitSound.Running:
                case BaitSound.DistantFootsteps: return stepClip;
                case BaitSound.Item:
                case BaitSound.ItemDrop: return dropClip;
                case BaitSound.ItemPickup: return pickupClip;
                case BaitSound.DoorOpen: return doorClip;
                case BaitSound.DoorClose: return doorCloseClip;
                case BaitSound.MetalImpact: return crowbarClip;
                case BaitSound.FlashlightClick: return flashClip;
                case BaitSound.RadioStatic: return radioClip;
                case BaitSound.MeowAlarm:
                case BaitSound.CatDistress: return alarmClip;
                case BaitSound.Meow:
                case BaitSound.MeowDouble: return meowClip;
                default: return null;
            }
        }

        bool PlayBait(EnemyAI enemy, BaitSound sound, float now, int eventId)
        {
            if (sound == BaitSound.Footsteps) CacheStep(StartOfRound.Instance);
            AudioClip clip = BaitClip(sound);
            if (clip == null)
            {
                string why = sound == BaitSound.Footsteps ? stepsReason : "clip_missing";
                Logger.LogInfo("CEGA outcome: Uncanny.BaitRejected op=bait-" + eventId + " stage=failed reason=" + why + " sound=" + sound);
                return false;
            }
            AudioSource source = FreeVoice();
            if (source == null)
            {
                int freeVoices = leases == null ? 0 : leases.FreeCount();
                int heldVoices = voices == null ? 0 : voices.Length - freeVoices;
                Logger.LogInfo("CEGA outcome: Uncanny.BaitRejected op=bait-" + ((int)sound).ToString() + " stage=failed reason=" + PoolReason() + " held=" + heldVoices.ToString() + " free=" + freeVoices.ToString());
                return false;
            }
            source.transform.SetParent(rig.transform, true);
            source.transform.position = enemy.transform.position;
            source.maxDistance = 22f;
            float volume = BaitRules.MeowCount(sound) > 0 || sound == BaitSound.CatDistress ? catLoudness : 0.35f;
            int baitSlot = VoiceSlot(source);
            int plannedBait = sound == BaitSound.MeowDouble ? 2 : 1;
            if (leases == null || !leases.Reserve(baitSlot, 1000 + (int)sound, audioGeneration, plannedBait, true) || !leases.NotePlay(baitSlot, audioGeneration)) return false;
            leases.Arm(baitSlot, now + 8f);
            Play(source, clip, volume, true);
            if (sound == BaitSound.Running) source.pitch = 1.18f;
            if (sound == BaitSound.DistantFootsteps) { source.maxDistance = 35f; source.volume *= 0.55f; }
            baitActor = enemy.GetInstanceID();
            RememberBait(baitActor, now + (sound == BaitSound.MeowDouble ? 2.5f : 1.5f));
            Logger.LogInfo("CEGA outcome: Uncanny.BaitPlayStarted op=bait-" + eventId + " stage=started sound=" + sound + " profile=" + KindOf(enemy) + " generation=" + roundGeneration);
            if (sound == BaitSound.MeowDouble)
            {
                pendingSource = source;
                pendingClip = clip;
                pendingAt = now + BaitWire.GapSeconds(BaitWire.GapTenths(baitEvents + 1));
                pendingEnemy = enemy;
            }
            return true;
        }


        void SamplePlayers(float now, StartOfRound round)
        {
            roster.Begin();
            if (round.allPlayerScripts != null)
            {
                for (int i = 0; i < round.allPlayerScripts.Length; i++)
                {
                    PlayerControllerB player = round.allPlayerScripts[i];
                    if (!DonorPresent(round, player, i)) continue;
                    bool alive = player.isPlayerControlled && !player.isPlayerDead;
                    MemoryProfile profile = roster.Observe(player.actualClientId, player.GetInstanceID(), alive);
                    if (!alive || profile == null || profile.Frozen) continue;
                    int mode = player.isCrouching ? 2 : player.isSprinting ? 1 : Slow(player) ? 3 : 0;
                    MimicMemory.NoteMotion(profile, now, mode, 0.5f);
                    MimicMemory.NoteHeading(profile, player.transform.eulerAngles.y);
                    Vector3 position = player.transform.position;
                    MimicMemory.NotePoint(profile, now, position.x, position.y, position.z);
                    if (player.performingEmote) MimicMemory.NoteEmote(profile, 0);
                    GrabbableObject held = player.currentlyHeldObjectServer != null ? player.currentlyHeldObjectServer : player.currentlyHeldObject;
                    if (held != null && held.itemProperties != null && held.itemProperties.itemName != null)
                        MimicMemory.NoteItem(profile, Bucket(held.itemProperties.itemName));
                    MimicMemory.DropOldPoints(profile, now);
                }
            }
            RoundManager manager = RoundManager.Instance;
            if (manager != null && manager.SpawnedEnemies != null)
            {
                for (int i = 0; i < manager.SpawnedEnemies.Count; i++)
                {
                    MaskedPlayerEnemy mimic = manager.SpawnedEnemies[i] as MaskedPlayerEnemy;
                    if (mimic == null || mimic.isEnemyDead) continue;
                    PlayerControllerB donor = mimic.mimickingPlayer;
                    roster.BindActor(mimic.GetInstanceID(), donor == null ? 0UL : donor.actualClientId, donor == null ? 0 : donor.GetInstanceID());
                }
            }
            roster.End();
            if (now >= nextMemoryWindow)
            {
                nextMemoryWindow = now + 30f;
                int count = book.CopyUsed(usedDonors);
                long walks = 0, runs = 0, crouches = 0, stops = 0;
                for (int i = 0; i < count; i++)
                {
                    MemoryProfile p = book.Find(usedDonors[i]);
                    if (p == null) continue;
                    walks += p.Walks; runs += p.Runs; crouches += p.Crouches; stops += p.Stops;
                }
                Logger.LogInfo("CEGA outcome: Mimic.MemoryWindow op=window-" + (++memoryWindow).ToString()
                    + " stage=aggregate profileCount=" + count.ToString() + " walkCount=" + walks.ToString()
                    + " runCount=" + runs.ToString() + " crouchCount=" + crouches.ToString() + " stopCount=" + stops.ToString());
            }
        }

        static bool DonorPresent(StartOfRound round, PlayerControllerB player, int index)
        {
            NetworkManager network = NetworkManager.Singleton;
            return player != null && player.IsSpawned && network != null && network.IsServer
                && MemoryRoster.MatchesPlayer(round.ClientPlayerList, player.actualClientId, index,
                    player.isPlayerControlled, player.isPlayerDead, network.IsHost &&
                    player.actualClientId == network.LocalClientId && player == round.localPlayerController)
                && network.ConnectedClients.ContainsKey(player.actualClientId);
        }

        void ConsiderMemory(float now)
        {
            ServiceMemory(now);
            if (pausedMimic != null) return;
            RoundManager manager = RoundManager.Instance;
            if (manager == null || manager.SpawnedEnemies == null) return;
            for (int i = 0; i < manager.SpawnedEnemies.Count; i++)
            {
                MaskedPlayerEnemy mimic = manager.SpawnedEnemies[i] as MaskedPlayerEnemy;
                if (mimic == null || mimic.isEnemyDead || !mimic.IsOwner) continue;
                PlayerControllerB donor = mimic.mimickingPlayer;
                ulong token = roster.BindActor(mimic.GetInstanceID(), donor == null ? 0UL : donor.actualClientId, donor == null ? 0 : donor.GetInstanceID());
                MemoryProfile profile = book.Find(token);
                if (profile == null) continue;
                MemoryPhase phase = PhaseOf(mimic);
                if (phase != MemoryPhase.Search) continue;
                MemoryAct act = MimicMemory.Choose(profile, token, token, phase, true, routeSteering.Value, now, NextRoll());
                if (act == MemoryAct.None) continue;
                if ((act == MemoryAct.Crouch || act == MemoryAct.Glance) && now < nextMemoryPose) continue;
                StartMemory(mimic, profile, act, now);
                if (pausedMimic != null) break;
            }
        }

        static bool AgentReady(MaskedPlayerEnemy mimic)
        {
            return mimic != null && mimic.agent != null && mimic.agent.enabled && mimic.agent.isOnNavMesh;
        }

        static bool CanOwnMemory(MaskedPlayerEnemy mimic)
        {
            NetworkManager net = NetworkManager.Singleton;
            return mimic != null && net != null && net.IsServer && mimic.IsSpawned && mimic.IsOwner;
        }

        void MemoryEvent(string name, long operation, MemoryAct action, string stage, string reason)
        {
            Logger.LogInfo("CEGA outcome: Mimic." + name + " op=memory-" + operation.ToString()
                + " stage=" + stage + " act=" + action.ToString().ToLowerInvariant() + " reason=" + reason
                + " donorRef=d-" + eventDonor.ToString() + " profileRevision=" + eventRevision.ToString()
                + " actorRef=a-" + eventActor.ToString());
        }

        void MemoryStatus(string state, ulong token, long revision)
        {
            Logger.LogInfo("CEGA outcome: Mimic.MemoryProfileStatus op=profile-" + token.ToString()
                + " stage=" + state + " donorRef=d-" + token.ToString() + " profileRevision=" + revision.ToString());
        }

        void StartMemory(MaskedPlayerEnemy mimic, MemoryProfile profile, MemoryAct action, float now)
        {
            long operation = ++memoryOperation;
            eventDonor = profile.SessionId;
            eventRevision = profile.Revision;
            eventActor = mimic.GetInstanceID();
            MemoryEvent("MemorySelected", operation, action, "selected", "eligible");
            if (!CanOwnMemory(mimic) || !AgentReady(mimic) || PhaseOf(mimic) != MemoryPhase.Search)
            {
                MemoryEvent("MemoryRejected", operation, action, "rejected", "invalid_state");
                MemoryEvent("AILeaseResult", operation, action, "denied", "invalid_state");
                return;
            }
            if ((action == MemoryAct.Pause || action == MemoryAct.Toward) && mimic.agent.isStopped)
            {
                MemoryEvent("MemoryRejected", operation, action, "rejected", "agent_already_stopped");
                MemoryEvent("AILeaseResult", operation, action, "denied", "agent_already_stopped");
                return;
            }
            if ((action == MemoryAct.Crouch || action == MemoryAct.Glance) && now < nextMemoryPose)
            {
                MemoryEvent("MemoryRejected", operation, action, "rejected", "pose_cooldown");
                MemoryEvent("AILeaseResult", operation, action, "denied", "pose_cooldown");
                return;
            }
            if (pausedMimic != null)
            {
                MemoryEvent("MemoryRejected", operation, action, "rejected", "arbiter_busy");
                MemoryEvent("AILeaseResult", operation, action, "denied", "arbiter_busy");
                return;
            }
            if (acquireMemory == null || ownsMemory == null || releaseMemory == null
                || !acquireMemory(mimic, operation, mimic.OwnerClientId, PreemptMemory))
            {
                MemoryEvent("MemoryRejected", operation, action, "rejected", "arbiter_busy");
                MemoryEvent("AILeaseResult", operation, action, "denied", "arbiter_busy");
                return;
            }
            pausedMimic = mimic;
            memoryOwner = mimic.OwnerClientId;
            activeMemory = action;
            activeOperation = operation;
            memoryChanged = false;
            // Preserve the pose cooldown from the original ownership guard.
            if (action == MemoryAct.Crouch || action == MemoryAct.Glance) nextMemoryPose = now + 5f;
            MemoryEvent("AILeaseResult", operation, action, "acquired", "owner_verified");
            // Preserve the existing pause duration. Other actions use the same short lease.
            pauseUntil = now + 0.6f;
            try
            {
                if (action == MemoryAct.Pause && !mimic.agent.isStopped)
                {
                    mimic.agent.isStopped = true;
                    memoryChanged = mimic.agent.isStopped;
                }
                else if (action == MemoryAct.Crouch && crouchField != null && !Crouching(mimic))
                {
                    mimic.SetCrouchingServerRpc(true);
                    memoryChanged = Crouching(mimic);
                }
                else if (action == MemoryAct.Glance && focusField != null && lookTimerField != null)
                {
                    Vector3 direction = (mimic.transform.forward + mimic.transform.right *
                        (profile.TurnSign * 0.5f)).normalized;
                    mimic.LookAtDirectionServerRpc(direction, 0.6f, 0f);
                    memoryDestination = Focus(mimic);
                    memoryChanged = LookTimer(mimic) > 0f;
                }
                else if (action == MemoryAct.Toward && profile.HasDirection)
                {
                    NavMeshHit hit;
                    Vector3 target = mimic.agent.nextPosition + new Vector3(profile.DirectionX, 0f, profile.DirectionZ) * MimicMemory.PointDistance;
                    float x, y, z;
                    if (routeSteering.Value && MimicMemory.TryPoint(profile, now, NextRoll(), out x, out y, out z))
                        target = new Vector3(x, y, z);
                    if (mimic.agent.hasPath && NavMesh.SamplePosition(target, out hit, 2f, mimic.agent.areaMask)
                        && NavMesh.CalculatePath(mimic.agent.nextPosition, hit.position, mimic.agent.areaMask, memoryPath)
                        && memoryPath.status == NavMeshPathStatus.PathComplete)
                    {
                        memoryBaseline = mimic.agent.path;
                        memoryDestination = hit.position;
                        memoryChanged = mimic.agent.SetPath(memoryPath);
                        if (memoryChanged && (mimic.agent.destination - memoryDestination).sqrMagnitude >= 1f)
                        {
                            MemoryEvent("MemoryRejected", operation, action, "rejected", "destination_readback");
                            CancelMemory();
                            return;
                        }
                    }
                }
                if (memoryChanged)
                {
                    MemoryEvent("MemoryApplied", operation, action, "applied", "readback");
                    return;
                }
                MemoryEvent("MemoryRejected", operation, action, "rejected", "readback_failed");
            }
            catch (Exception)
            {
                MemoryEvent("MemoryRejected", operation, action, "rejected", "adapter_error");
            }
            CancelMemory();
        }

        void PreemptMemory()
        {
            if (activeOperation != 0)
                MemoryEvent("AILeaseResult", activeOperation, activeMemory, "cancelled", "scene_preempted");
            CancelMemory();
        }

        void ServiceMemory(float now)
        {
            if (pausedMimic == null)
            {
                if (activeOperation != 0) CancelMemory();
                return;
            }
            if (now >= pauseUntil || !CanOwnMemory(pausedMimic) || pausedMimic.OwnerClientId != memoryOwner
                || ownsMemory == null || !ownsMemory(pausedMimic, activeOperation, memoryOwner)
                || !AgentReady(pausedMimic) || PhaseOf(pausedMimic) != MemoryPhase.Search)
                CancelMemory();
        }

        void CancelMemory()
        {
            if (activeOperation == 0) return;
            MaskedPlayerEnemy mimic = pausedMimic;
            bool restored = false;
            try
            {
                if (memoryChanged && CanOwnMemory(mimic) && mimic.OwnerClientId == memoryOwner
                    && ownsMemory != null && ownsMemory(mimic, activeOperation, memoryOwner))
                {
                    if (activeMemory == MemoryAct.Pause && AgentReady(mimic) && mimic.agent.isStopped)
                    { mimic.agent.isStopped = false; restored = !mimic.agent.isStopped; }
                    else if (activeMemory == MemoryAct.Crouch && Crouching(mimic))
                    { mimic.SetCrouchingServerRpc(false); restored = !Crouching(mimic); }
                    else if (activeMemory == MemoryAct.Glance)
                    {
                        if (LookTimer(mimic) <= 0f) restored = true;
                        else if ((Focus(mimic) - memoryDestination).sqrMagnitude <= 0.01f)
                        {
                            mimic.LookAtDirectionServerRpc((memoryDestination - mimic.transform.position).normalized, 0f, 0f);
                            restored = LookTimer(mimic) <= 0f;
                        }
                    }
                    else if (activeMemory == MemoryAct.Toward && AgentReady(mimic) && memoryBaseline != null
                        && (mimic.agent.destination - memoryDestination).sqrMagnitude < 1f)
                    { restored = mimic.agent.SetPath(memoryBaseline); }
                }
            }
            catch (Exception) { restored = false; }
            if (releaseMemory != null && mimic != null) releaseMemory(mimic, activeOperation, memoryOwner);
            MemoryEvent("MemoryReleased", activeOperation, activeMemory, "released",
                !memoryChanged ? "no_change" : restored ? "restored" : "ownership_or_state_changed");
            MemoryEvent("AILeaseResult", activeOperation, activeMemory, "released",
                !memoryChanged ? "no_change" : restored ? "restored" : "ownership_or_state_changed");
            pausedMimic = null;
            activeOperation = 0;
            activeMemory = MemoryAct.None;
            memoryChanged = false;
            memoryBaseline = null;
        }

        MemoryPhase PhaseOf(MaskedPlayerEnemy mimic)
        {
            if (mimic.isEnemyDead) return MemoryPhase.Dead;
            if (mimic.stunNormalizedTimer > 0f || mimic.stunnedIndefinitely > 0) return MemoryPhase.Stunned;
            if (mimic.inSpecialAnimation) return MemoryPhase.Special;
            if (SceneRunning(mimic)) return MemoryPhase.PlayerAct;
            // The player-action gate must be available before changing AI state.
            if (sceneRunning == null) return MemoryPhase.Special;
            return MimicMemory.Decide(false, false, false, false, mimic.targetPlayer != null, mimic.movingTowardsTargetPlayer, "Unverified");
        }

        HorrorMoment BuildMoment(float now, StartOfRound round, PlayerControllerB local)
        {
            HorrorMoment moment = new HorrorMoment();
            moment.Loading = local == null || (!local.isPlayerControlled && !local.isPlayerDead);
            moment.Spectating = local != null && local.isPlayerDead;
            moment.Menu = local != null && (local.inSpecialMenu || local.inTerminalMenu);
            moment.Cutscene = (round != null && round.firingPlayersCutsceneRunning) || (local != null && local.inSpecialInteractAnimation);
            moment.Landed = round != null && round.shipHasLanded;
            moment.OnShip = local != null && local.isInHangarShipRoom;
            moment.ShipAllowed = allowShip.Value;
            moment.UnderAttack = Hunted(local);
            moment.Dead = local != null && local.isPlayerDead;
            moment.RoundActive = moment.Landed;
            moment.SinceLanding = landedAt < 0f ? 0f : now - landedAt;
            moment.SinceDamage = UncannyDamage.Last < 0f ? -1f : now - UncannyDamage.Last;
            return moment;
        }

        bool Hunted(PlayerControllerB local)
        {
            RoundManager manager = RoundManager.Instance;
            if (local == null || manager == null || manager.SpawnedEnemies == null) return false;
            for (int i = 0; i < manager.SpawnedEnemies.Count; i++)
            {
                EnemyAI enemy = manager.SpawnedEnemies[i];
                if (enemy == null || enemy.targetPlayer != local) continue;
                if (Vector3.Distance(enemy.transform.position, local.transform.position) < 6f) return true;
            }
            return false;
        }

        FieldInfo vanillaFear;
        bool fearModLooked;
        float nextFearLook;

        void LookFearMod(float now)
        {
            if (fearModLooked || now < nextFearLook) return;
            nextFearLook = now + 5f;
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length; i++)
            {
                AssemblyName name = loaded[i].GetName();
                if (name == null || name.Name != "FearOverhauled") continue;
                Type type = loaded[i].GetType("FearOverhauled.FearOverhauledMod");
                mood.FearPackagePresent = true;
                mood.FearModPresent = type != null;
                FieldInfo fearField = typeof(StartOfRound).GetField("fearLevel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                mood.FearMemberResolved = fearField != null && fearField.FieldType == typeof(float);
                Type patch = loaded[i].GetType("FearOverhauled.Patches.PlayerControllerBPatch");
                MethodInfo post = patch == null ? null : patch.GetMethod("PostUpdate", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                mood.FearPatchInstalled = PatchInstalled(post);
                mood.FearPatchReady = mood.FearPatchInstalled;
                mood.FearPatchObserved = false;
                mood.FearEffectConfigured = false;
                mood.FearEffectObserved = false;
                mood.FearEffects = "unconfirmed";
                if (type != null) fearModLooked = true;
                return;
            }
        }

        static bool PatchInstalled(MethodInfo post)
        {
            if (post == null) return false;
            try
            {
                MethodInfo update = typeof(PlayerControllerB).GetMethod("Update", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (update == null) return false;
                Patches patches = Harmony.GetPatchInfo(update);
                if (patches == null || patches.Postfixes == null) return false;
                foreach (Patch item in patches.Postfixes)
                {
                    if (item != null && item.PatchMethod == post) return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        HorrorScale.MoodReading ReadFear(StartOfRound round, PlayerControllerB local)
        {
            if (round == null || local == null || local.isPlayerDead || !local.isPlayerControlled)
                return HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.PlayerNotReady);
            LookFearMod(Time.realtimeSinceStartup);
            mood.FearSourceKind = "vanilla_fear";
            if (vanillaFear == null)
                vanillaFear = typeof(StartOfRound).GetField("fearLevel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (vanillaFear == null || vanillaFear.FieldType != typeof(float))
                return HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.MemberMissing);
            object raw = vanillaFear.GetValue(round);
            if (!(raw is float)) return HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.InvalidNumber);
            return HorrorScale.MoodReading.FromRange((float)raw, 0f, 1f);
        }

        bool StressDaylight()
        {
            if (TimeOfDay.Instance == null || dayFractionField == null) return false;
            try
            {
                object raw = dayFractionField.GetValue(TimeOfDay.Instance);
                return raw is float && (float)raw >= 0f && (float)raw < 0.75f;
            }
            catch (Exception) { return false; }
        }

        void PollStress(float now)
        {
            StartOfRound round = StartOfRound.Instance;
            PlayerControllerB local = round == null ? null : round.localPlayerController;
            bool active = stressEnabled.Value && round != null && round.shipHasLanded && local != null && local.isPlayerControlled && !local.isPlayerDead;
            if (!stress.Scope(roundGeneration, local == null ? -1 : unchecked((int)local.playerClientId), active))
            {
                stressPeak = stressSum = stressWindowPeak = stressWindowStart = 0f;
                stressSamples = stressWindowShocks = 0; stressPeakValid = stressChase = stressDamage = false;
                nextStressPoll = now; nextStressReport = now + 15f;
                if (stressEnabled.Value) { lastHealth = -1; damageUntil = -1f; }
            }
            if (!active || now < nextStressPoll) return;
            nextStressPoll = now + 0.1f;
            HorrorScale.MoodReading fear = ReadFear(round, local);
            if (fear.Valid) { stressPeakValid = true; stressPeak = Math.Max(stressPeak, fear.Normalized); }
            stress.Observe(now, fear.Valid, fear.Normalized, stressChase, stressDamage, stressHold.Value, stressShock.Value);
        }

        void PublishSample(long nowMs, StartOfRound round, PlayerControllerB local, bool report, bool flush)
        {
            mood.SetConsent(report);
            bool roundLanded = round != null && round.shipHasLanded;
            bool alive = local != null && !local.isPlayerDead;
            bool controlled = local != null && local.isPlayerControlled;
            bool spectating = local != null && local.isPlayerDead;
            int playerId = local == null ? -1 : unchecked((int)local.playerClientId);
            if (!flush && mood.OriginMs >= 0 && (nowMs - mood.OriginMs) / 1000 <= mood.LastSlot)
            {
                mood.NoteLife(nowMs, roundLanded, alive, controlled, spectating, roundGeneration, playerId);
                return;
            }
            LookMood();
            HorrorScale.MoodReading fear = ReadFear(round, local);
            HorrorScale.MoodReading insanity = ReadInsanity();
            HorrorScale.IntensityResult intensity = HorrorScale.IntensityResult.From(insanity, fear);
            MoodSample sample = new MoodSample();
            sample.SampleTime = nowMs / 1000f;
            sample.RoundGeneration = roundGeneration;
            sample.PlayerId = playerId;
            sample.LifeKnown = true;
            sample.RoundLanded = roundLanded;
            sample.PlayerAlive = alive;
            sample.PlayerControlled = controlled;
            sample.Spectating = spectating;
            sample.Landed = roundLanded;
            sample.FearStatus = fear.Status;
            sample.FearValid = fear.Valid;
            sample.FearRaw = fear.Valid ? fear.Raw : 0f;
            sample.FearNormalized = fear.Valid ? fear.Normalized : 0f;
            sample.InsanityStatus = insanity.Status;
            sample.InsanityValid = insanity.Valid;
            sample.InsanityRaw = insanity.Valid ? insanity.Raw : 0f;
            sample.InsanityNormalized = insanity.Valid ? insanity.Normalized : 0f;
            sample.Intensity = intensity.Available ? intensity.Value : -1f;
            sample.IntensityLevel = intensity.Available ? intensity.Level : -1;
            sample.Context = MoodContext(round, local);
            sample.NearbyPlayers = NearbyPlayers(round, local);
            sample.NearbyEnemies = NearbyEnemies(local);
            sample.ThreatActive = sample.NearbyEnemies > 0;
            sample.Chased = Chased(local);
            sample.RecentDamage = TookDamage(local);
            stressChase = sample.Chased;
            stressDamage = sample.RecentDamage;
            if (stressEnabled.Value && roundLanded && alive && controlled)
            {
                float recovery = sample.NearbyPlayers > 0 ? stressTeam.Value : stressInside.Value;
                if (local.isInHangarShipRoom) recovery = stressShip.Value;
                else if (!local.isInsideFactory) recovery = StressDaylight() ? stressDay.Value : stressNight.Value;
                stress.Observe(sample.SampleTime, fear.Valid, fear.Normalized, stressChase, stressDamage, stressHold.Value, stressShock.Value);
                stress.Sample(sample.SampleTime, roundGeneration, playerId, true,
                    stressPeakValid || fear.Valid, Math.Max(stressPeak, fear.Valid ? fear.Normalized : 0f),
                    StressAccumulator.Bounded(recovery, 0f, 0.05f), stressChase || stressDamage, stressGain.Value);
                stressPeak = 0f; stressPeakValid = false;
                if (report) { stressSamples++; stressSum += stress.Value; stressWindowPeak = Math.Max(stressWindowPeak, stress.Value); }
                if (report && sample.SampleTime >= nextStressReport)
                {
                    nextStressReport = sample.SampleTime + 15f;
                    Logger.LogInfo("CEGA outcome: Stress.Window op=stress stage=sample stress=" + HorrorScale.Num5(stress.Value)
                        + " start=" + HorrorScale.Num5(stressWindowStart) + " peak=" + HorrorScale.Num5(stressWindowPeak)
                        + " mean=" + HorrorScale.Num5(stressSum / stressSamples) + " stressStage=" + stress.Stage
                        + " samples=" + stressSamples + " shocks=" + (stress.Shocks - stressWindowShocks)
                        + " fearValid=" + fear.Valid + " chased=" + stressChase + " recoveryHold=" + (sample.SampleTime < stress.RecoveryUntil));
                    stressWindowStart = stress.Value; stressWindowShocks = stress.Shocks;
                    stressSamples = 0; stressSum = 0f; stressWindowPeak = stress.Value;
                }
            }
            int count = mood.Service(nowMs, true, sample, true, moodLines, flush);
            if (!report) return;
            for (int i = 0; i < count; i++) if (moodLines[i] != null) Logger.LogInfo(moodLines[i]);
        }

        bool ReportMood(float now)
        {
            if (!reportsFound && now >= nextReportLook)
            {
                nextReportLook = now + 5f;
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length && reportsMood == null; i++)
                {
                    Type type = loaded[i].GetType("CEGACompany.DiagnosticsPlugin");
                    if (type != null) reportsMood = type.GetField("ReportsMood", BindingFlags.Public | BindingFlags.Static);
                }
                reportsFound = reportsMood != null;
            }
            if (reportsMood == null) return false;
            object value = reportsMood.GetValue(null);
            return value is bool && (bool)value;
        }

        static string MoodContext(StartOfRound round, PlayerControllerB local)
        {
            string text = round != null && round.shipHasLanded ? "landed" : "orbit";
            if (local != null && local.isInsideFactory) text += "_inside";
            if (local != null && local.isInHangarShipRoom) text += "_ship";
            text += local != null && local.isPlayerDead ? "_dead" : "_alive";
            return text;
        }

        static int NearbyPlayers(StartOfRound round, PlayerControllerB local)
        {
            if (round == null || local == null || round.allPlayerScripts == null) return 0;
            int count = 0;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (player == null || player == local || !player.isPlayerControlled || player.isPlayerDead) continue;
                if (Vector3.Distance(player.transform.position, local.transform.position) < 15f) count++;
            }
            return count > 8 ? 8 : count;
        }

        int NearbyEnemies(PlayerControllerB local)
        {
            RoundManager manager = RoundManager.Instance;
            if (local == null || manager == null || manager.SpawnedEnemies == null) return 0;
            int count = 0;
            for (int i = 0; i < manager.SpawnedEnemies.Count; i++)
            {
                EnemyAI enemy = manager.SpawnedEnemies[i];
                if (enemy == null || enemy.isEnemyDead) continue;
                if (Vector3.Distance(enemy.transform.position, local.transform.position) < 20f) count++;
            }
            return count > 15 ? 15 : count;
        }

        bool Chased(PlayerControllerB local)
        {
            RoundManager manager = RoundManager.Instance;
            if (local == null || manager == null || manager.SpawnedEnemies == null) return false;
            for (int i = 0; i < manager.SpawnedEnemies.Count; i++)
            {
                EnemyAI enemy = manager.SpawnedEnemies[i];
                if (enemy == null || enemy.isEnemyDead || enemy.targetPlayer != local) continue;
                if (Vector3.Distance(enemy.transform.position, local.transform.position) < 20f) return true;
            }
            return false;
        }

        int lastHealth = -1;
        float damageUntil;

        bool TookDamage(PlayerControllerB local)
        {
            if (local == null) return false;
            if (lastHealth >= 0 && local.health < lastHealth) damageUntil = Time.realtimeSinceStartup + 3f;
            lastHealth = local.health;
            return Time.realtimeSinceStartup <= damageUntil;
        }

        HorrorScale.IntensityResult ReadIntensity(StartOfRound round, PlayerControllerB local)
        {
            LookMood();
            return HorrorScale.IntensityResult.From(ReadInsanity(), ReadFear(round, local));
        }

        HorrorScale.MoodReading ReadInsanity()
        {
            if (insanityValue == null) return HorrorScale.MoodReading.Unknown(insanityTypeSeen ? HorrorScale.MoodStatus.MemberMissing : HorrorScale.MoodStatus.PackageMissing);
            try
            {
                object raw = insanityValue.Invoke(null, null);
                if (!(raw is float)) return HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.InvalidNumber);
                return HorrorScale.MoodReading.FromRange((float)raw, 0f, 100f);
            }
            catch (Exception)
            {
                insanityValue = null;
                UncannyStats.AdapterErrors++;
                return HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.ReadFailed);
            }
        }

        bool insanityTypeSeen;

        void LookMood()
        {
            if (Time.time < nextMoodLook) return;
            nextMoodLook = Time.time + 5f;
            if (insanityValue != null) return;
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (insanityValue != null) return;
                Type manager = loaded[i].GetType("InsanityMod.Managers.InsanityManager");
                if (manager == null) continue;
                insanityTypeSeen = true;
                PropertyInfo property = manager.GetProperty("Insanity", BindingFlags.Public | BindingFlags.Static);
                if (property != null) insanityValue = property.GetGetMethod();
            }
        }

        void CacheCats()
        {
            if (meowClip != null && Time.time < nextCatLook) return;
            if (meowClip == null && Time.time < nextCatLook) return;
            nextCatLook = Time.time + 8f;
            Type type = null;
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length && type == null; i++) type = loaded[i].GetType("NeedyCats.NeedyCatProp");
            if (type == null) return;
            ReadStaticClips(type);
            UnityEngine.Object[] found = Resources.FindObjectsOfTypeAll(type);
            catsLooked = true;
            FieldInfo noise = type.GetField("noiseSFX", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo flee = type.GetField("fleeSFX", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo loud = type.GetField("maxLoudness", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            catCount = 0;
            for (int i = 0; i < found.Length && catCount < cats.Length; i++)
            {
                MonoBehaviour cat = found[i] as MonoBehaviour;
                if (cat == null || !cat.gameObject.scene.IsValid()) 
                {
                    if (cat != null) ReadCatClips(cat, noise, flee, loud);
                    continue;
                }
                cats[catCount] = cat.transform;
                catCount++;
                ReadCatClips(cat, noise, flee, loud);
            }
        }

        void ReadStaticClips(Type type)
        {
            if (type == null || (meowClip != null && alarmClip != null)) return;
            FieldInfo noise = type.GetField("noiseSFX", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo flee = type.GetField("fleeSFX", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (noise != null && noise.IsStatic) TakeNamed(noise.GetValue(null), true);
            if (flee != null && flee.IsStatic) TakeNamed(flee.GetValue(null), false);
        }

        void TakeNamed(object value, bool meow)
        {
            AudioClip clip = value as AudioClip;
            if (clip == null)
            {
                AudioClip[] clips = value as AudioClip[];
                if (clips != null && clips.Length > 0) clip = clips[0];
            }
            if (clip == null) return;
            if (meow && meowClip == null) meowClip = clip;
            if (!meow && alarmClip == null) alarmClip = clip;
        }

        void ReadCatClips(MonoBehaviour cat, FieldInfo noise, FieldInfo flee, FieldInfo loud)
        {
            if (meowClip == null && noise != null)
            {
                AudioClip[] clips = noise.GetValue(cat) as AudioClip[];
                if (clips != null && clips.Length > 0) meowClip = clips[0];
            }
            if (alarmClip == null && flee != null)
            {
                AudioClip[] clips = flee.GetValue(cat) as AudioClip[];
                if (clips != null && clips.Length > 0) alarmClip = clips[0];
            }
            if (loud != null)
            {
                object value = loud.GetValue(cat);
                if (value is float && (float)value > 0f) catLoudness = (float)value;
            }
        }

        bool GirlLaughReady()
        {
            Type girl = AccessTools.TypeByName("DressGirlAI");
            if (girl == null) return false;
            FieldInfo[] fields = girl.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].FieldType != typeof(AudioClip) && fields[i].FieldType != typeof(AudioClip[])) continue;
                if (fields[i].Name.IndexOf("laugh", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        bool CacheStep(StartOfRound round)
        {
            if (stepClip != null && stepGeneration == audioGeneration) return true;
            if (Time.time < nextStepLook) return stepClip != null && stepGeneration == audioGeneration;
            stepProbes++;
            nextStepLook = Time.time + (stepsReason == "member_missing" ? 60f : FootstepCatalog.ProbeDelay(stepProbes));
            if (catalogField == null) catalogField = typeof(StartOfRound).GetField(FootstepCatalog.CatalogMember, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            bool member = catalogField != null;
            bool typeOk = member && catalogField.FieldType.IsArray;
            int surfaces = -1;
            int valid = 0;
            bool threw = false;
            AudioClip[] chosen = null;
            if (round != null && member && typeOk)
            {
                try
                {
                    Array list = catalogField.GetValue(round) as Array;
                    surfaces = list == null ? -1 : list.Length;
                    int surface = 0;
                    // Shared bait must resolve the same surface on every peer.
                    if (list != null && list.Length > 0)
                    {
                        if (surface < 0 || surface >= list.Length) surface = 0;
                        object row = list.GetValue(surface);
                        if (row != null && surfaceClipsField == null) surfaceClipsField = row.GetType().GetField(FootstepCatalog.ClipMember, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (row != null && surfaceClipsField != null)
                        {
                            chosen = surfaceClipsField.GetValue(row) as AudioClip[];
                            if (chosen != null) for (int i = 0; i < chosen.Length; i++) if (chosen[i] != null) valid++;
                            // Some surfaces have no clips; use another real game surface.
                            for (int j = 0; valid == 0 && j < list.Length; j++)
                            {
                                object fallback = list.GetValue(j);
                                if (fallback == null || !surfaceClipsField.DeclaringType.IsInstanceOfType(fallback)) continue;
                                chosen = surfaceClipsField.GetValue(fallback) as AudioClip[];
                                if (chosen != null) for (int k = 0; k < chosen.Length; k++) if (chosen[k] != null) valid++;
                            }
                        }
                    }
                }
                catch (Exception)
                {
                    threw = true;
                }
            }
            string reason = FootstepCatalog.Classify(round != null, member, typeOk, threw, surfaces, valid);
            if (reason != stepsReason)
                Logger.LogInfo("CEGA outcome: Horror.Rejected op=steps stage=asset reason=" + reason + " effect=Footsteps sourceKind=footstep");
            stepsReason = reason;
            if (!FootstepCatalog.Usable(reason))
            {
                stepClip = null;
                stepClips = null;
                return false;
            }
            stepClips = chosen;
            stepClip = null;
            for (int i = 0; i < chosen.Length; i++) if (chosen[i] != null) { stepClip = chosen[i]; break; }
            stepGeneration = audioGeneration;
            return stepClip != null;
        }

        AudioClip ClipForPulse()
        {
            if (stepClips == null || stepClips.Length == 0) return stepClip;
            int index = FootstepCatalog.Vary(stepClips.Length, series.Actual, horrorOp);
            if (index < 0 || index >= stepClips.Length || stepClips[index] == null) return stepClip;
            return stepClips[index];
        }

        void RefreshAudio()
        {
            CacheStep(StartOfRound.Instance);
            Door();
            CacheCats();
            Breath();
            Drop();
            Once(ref crowbarClip, "Shovel", "hitSFX");
            Once(ref flashClip, "FlashlightItem", "flashlightClips");
            Once(ref radioClip, "WalkieTalkie", "startTransmissionSFX");
            Once(ref ladderClip, "ExtensionLadderItem", "ladderExtendSFX");
        }

        bool[] ReadyMask()
        {
            bool[] ready = new bool[HorrorEvents.Count];
            ready[HorrorEvents.Footsteps] = stepClip != null;
            ready[HorrorEvents.Run] = stepClip != null;
            ready[HorrorEvents.Door] = doorClip != null;
            ready[HorrorEvents.Meow] = meowClip != null;
            ready[HorrorEvents.Drop] = dropClip != null;
            ready[HorrorEvents.Flash] = flashClip != null;
            ready[HorrorEvents.Radio] = radioClip != null;
            ready[HorrorEvents.Ladder] = ladderClip != null;
            ready[HorrorEvents.Crowbar] = crowbarClip != null;
            ready[HorrorEvents.Breath] = breathClip != null;
            for (int i = 0; i < horrorClips.Length; i++) ready[HorrorEvents.GirlLaugh + i] = HorrorReady(i);
            ready[HorrorEvents.Shadow] = playerMesh != null;
            ready[HorrorEvents.Silhouette] = playerMesh != null;
            ready[HorrorEvents.Employee] = playerMesh != null;
            ready[HorrorEvents.Vanish] = playerMesh != null;
            ready[HorrorEvents.Monster] = enemyMesh != null;
            ready[HorrorEvents.Item] = itemMesh != null;
            return ready;
        }

        bool ShowCopy(int id, Camera view, Vector3 spot, float life, Renderer[] copy = null)
        {
            ClearPhantom();
            Camera[] cameras = Camera.allCameras;
            int[] others = new int[cameras.Length];
            int count = 0;
            foreach (Camera camera in cameras)
                if (camera != null && camera != view) others[count++] = camera.cullingMask;
            VisibilityPlan isolation = HorrorVisibility.Plan(view.cullingMask, others);
            if (isolation.Layer < 0)
            {
                Logger.LogInfo("CEGA outcome: Horror.Rejected op=horror-" + id + " stage=failed reason=isolation_unverified");
                return false;
            }
            Renderer[] source = copy ?? (id == HorrorEvents.Monster ? enemyMesh : id == HorrorEvents.Item ? itemMesh : playerMesh);
            try { phantom = PhantomVisual.Create(source, view, isolation.Layer, id, spot); }
            catch (Exception error)
            {
                Logger.LogDebug("Phantom mesh capture failed: " + error.GetType().Name);
            }
            if (phantom == null)
            {
                Logger.LogInfo("CEGA outcome: Horror.Rejected op=horror-" + id + " stage=failed reason=unsupported_asset");
                return false;
            }
            if (isolation.Borrow) ApplyBorrow(view, isolation.Layer);
            phantomKind = id;
            phantomBorn = Time.time;
            phantomUntil = Time.time + life;
            UncannyStats.Phantoms = 1;
            return true;
        }

        void RefreshVisuals()
        {
            if (!horrorVisual.Value || Time.time < nextMeshLook) return;
            nextMeshLook = Time.time + 5f;
            StartOfRound round = StartOfRound.Instance;
            PlayerControllerB local = round == null ? null : round.localPlayerController;
            playerMesh = PhantomVisual.FindMeshes(local == null || local.thisPlayerModel == null ? null : local.thisPlayerModel.gameObject);
            enemyMesh = null;
            RoundManager manager = RoundManager.Instance;
            if (manager != null && manager.SpawnedEnemies != null)
                foreach (EnemyAI enemy in manager.SpawnedEnemies)
                    if (enemy != null && (enemyMesh = PhantomVisual.FindMeshes(enemy.gameObject)) != null) break;
            if (enemyMesh == null && round != null && round.currentLevel != null && round.currentLevel.Enemies != null)
                foreach (SpawnableEnemyWithRarity entry in round.currentLevel.Enemies)
                    if (entry.enemyType != null && (enemyMesh = PhantomVisual.FindMeshes(entry.enemyType.enemyPrefab)) != null) break;
            itemMesh = null;
            if (round != null && round.allItemsList != null && round.allItemsList.itemsList != null)
                foreach (Item item in round.allItemsList.itemsList)
                    if (item != null && item.isScrap && (itemMesh = PhantomVisual.FindMeshes(item.spawnPrefab)) != null) break;
        }

        public static int Lease(int instanceId)
        {
            if (current == null) return -1;
            if (current.baitEnabled != null && !current.baitEnabled.Value) return 0;
            if (current.baitMarks == null) return 0;
            float now = Time.time;
            for (int i = 0; i < current.baitMarks.Length; i++)
            {
                if (current.baitMarks[i] == 0) continue;
                if (now >= current.baitMarkUntil[i]) { current.baitMarks[i] = 0; continue; }
                if (current.baitMarks[i] == instanceId) return 1;
            }
            return 0;
        }

        AudioClip ClipFor(int id)
        {
            if (MoodPolicy.IsVoiceHorror(id) || id == HorrorEvents.MetalScrape || id == HorrorEvents.Knocking) return PickHorrorClip(id - HorrorEvents.GirlLaugh);
            if (id == HorrorEvents.Footsteps || id == HorrorEvents.Run) return CacheStep(StartOfRound.Instance) ? ClipForPulse() : null;
            if (id == HorrorEvents.Door) return Door();
            if (id == HorrorEvents.Meow)
            {
                CacheCats();
                return meowClip;
            }
            if (id == HorrorEvents.Drop) return Drop();
            if (id == HorrorEvents.Crowbar) return Once(ref crowbarClip, "Shovel", "hitSFX");
            if (id == HorrorEvents.Flash) return Once(ref flashClip, "FlashlightItem", "flashlightClips");
            if (id == HorrorEvents.Radio) return Once(ref radioClip, "WalkieTalkie", "startTransmissionSFX");
            if (id == HorrorEvents.Ladder) return Once(ref ladderClip, "ExtensionLadderItem", "ladderExtendSFX");
            if (id == HorrorEvents.Breath) return Breath();
            return null;
        }

        AudioClip Door()
        {
            if (doorClip != null && doorCloseClip != null) return doorClip;
            if (Time.time < nextDoorLook) return null;
            nextDoorLook = Time.time + 5f;
            SoundManager sound = SoundManager.Instance;
            if (sound != null && sound.woodDoorOpenSFX != null && sound.woodDoorOpenSFX.Length > 0) doorClip = sound.woodDoorOpenSFX[0];
            if (sound != null && sound.woodDoorCloseSFX != null && sound.woodDoorCloseSFX.Length > 0) doorCloseClip = sound.woodDoorCloseSFX[0];
            return doorClip;
        }

        AudioClip Drop()
        {
            if (dropClip != null) return dropClip;
            if (Time.time < nextDropLook) return null;
            nextDropLook = Time.time + 5f;
            UnityEngine.Object[] found = UnityEngine.Object.FindObjectsOfType(typeof(GrabbableObject));
            for (int i = 0; i < found.Length; i++)
            {
                GrabbableObject item = found[i] as GrabbableObject;
                if (item == null || item.itemProperties == null) continue;
                if (pickupClip == null) pickupClip = item.itemProperties.grabSFX;
                if (dropClip == null) dropClip = item.itemProperties.dropSFX;
                if (dropClip != null && pickupClip != null) break;
            }
            return dropClip;
        }

        AudioClip Breath()
        {
            if (breathClip != null) return breathClip;
            PlayerControllerB local = StartOfRound.Instance == null ? null : StartOfRound.Instance.localPlayerController;
            if (local == null) return null;
            if (breathField == null) breathField = typeof(PlayerControllerB).GetField("breathingSFX", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (breathField == null) return null;
            AudioClip[] clips = breathField.GetValue(local) as AudioClip[];
            if (clips != null)
            {
                for (int i = 0; i < clips.Length; i++) if (clips[i] != null) { breathClip = clips[i]; break; }
            }
            else breathClip = breathField.GetValue(local) as AudioClip;
            return breathClip;
        }

        AudioClip Once(ref AudioClip slot, string typeName, string fieldName)
        {
            if (slot != null) return slot;
            Type type = null;
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length && type == null; i++) type = loaded[i].GetType(typeName);
            if (type == null) return null;
            UnityEngine.Object[] found = UnityEngine.Object.FindObjectsOfType(type);
            if (found == null || found.Length == 0) return null;
            FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null) return null;
            object value = field.GetValue(found[0]);
            AudioClip[] many = value as AudioClip[];
            if (many != null && many.Length > 0) slot = many[0];
            else slot = value as AudioClip;
            return slot;
        }

        static bool TryPhantomSpot(Camera view, Vector3 forward, float side, int id, out Vector3 spot)
        {
            Vector3 eye = view.transform.position;
            Vector3 probe = eye + (forward * 0.88f + Vector3.Cross(Vector3.up, forward) * (0.48f * side)) * 6f;
            RaycastHit floor;
            spot = probe;
            if (!Physics.Raycast(probe + Vector3.up, Vector3.down, out floor, 7f, ~0, QueryTriggerInteraction.Ignore)
                || floor.normal.y < 0.65f) return false;
            spot = floor.point;
            float center = id == HorrorEvents.Shadow ? 0.06f : id == HorrorEvents.Item ? 0.23f : 0.85f;
            Vector3 target = spot + Vector3.up * center;
            Vector3 viewport = view.WorldToViewportPoint(target);
            return PhantomRules.InFrame(viewport.x, viewport.y, viewport.z)
                && !Physics.Linecast(eye, target, ~0, QueryTriggerInteraction.Ignore);
        }

        void ExpirePhantom(float now)
        {
            if (phantom == null) return;
            PlayerControllerB local = StartOfRound.Instance == null ? null : StartOfRound.Instance.localPlayerController;
            if (!horrorEnabled.Value || !horrorVisual.Value || !phantom.IsVisibleToPlayer() ||
                local == null || local.isPlayerDead || !local.isPlayerControlled || now >= phantomUntil)
            {
                ClearPhantom();
                return;
            }
            float distance = Vector3.Distance(local.transform.position, phantom.Root.transform.position);
            if ((phantomKind == HorrorEvents.Item && PhantomRules.ItemGone(distance, now - phantomBorn, phantomUntil - phantomBorn))
                || (phantomKind == HorrorEvents.Vanish && now - phantomBorn > 0.12f && phantom.LookedAt()))
                ClearPhantom();
        }

        void StopLocal(bool includeBait)
        {
            CancelCrewSequence("interrupted");
            ClearPhantom();
            if (leases != null) leases.Cancel(includeBait);
            ReleasePulses();
            if (!includeBait) return;
            pendingSource = null;
            pendingClip = null;
            pendingEnemy = null;
            if (voices == null) return;
            for (int i = 0; i < voices.Length; i++) if (voices[i] != null) voices[i].Stop();
        }

        bool SceneRunning(MaskedPlayerEnemy mimic)
        {
            if (!sceneLooked)
            {
                sceneLooked = true;
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length && sceneRunning == null; i++)
                {
                    Type gate = loaded[i].GetType("CEGACompany.PlayerActGate");
                    if (gate != null)
                    {
                        sceneRunning = gate.GetMethod("SceneRunning", BindingFlags.Public | BindingFlags.Static);
                        MethodInfo acquire = gate.GetMethod("AcquireMemory", BindingFlags.Public | BindingFlags.Static);
                        MethodInfo owns = gate.GetMethod("OwnsMemory", BindingFlags.Public | BindingFlags.Static);
                        MethodInfo release = gate.GetMethod("ReleaseMemory", BindingFlags.Public | BindingFlags.Static);
                        if (acquire != null && owns != null && release != null)
                        {
                            acquireMemory = (Func<MaskedPlayerEnemy, long, ulong, Action, bool>)Delegate.CreateDelegate(typeof(Func<MaskedPlayerEnemy, long, ulong, Action, bool>), acquire);
                            ownsMemory = (Func<MaskedPlayerEnemy, long, ulong, bool>)Delegate.CreateDelegate(typeof(Func<MaskedPlayerEnemy, long, ulong, bool>), owns);
                            releaseMemory = (Action<MaskedPlayerEnemy, long, ulong>)Delegate.CreateDelegate(typeof(Action<MaskedPlayerEnemy, long, ulong>), release);
                        }
                    }
                }
            }
            if (sceneRunning == null) return false;
            sceneArgs[0] = mimic;
            object value = sceneRunning.Invoke(null, sceneArgs);
            return value is bool && (bool)value;
        }

        static bool Slow(PlayerControllerB player)
        {
            CharacterController body = player.GetComponent<CharacterController>();
            return body == null || body.velocity.sqrMagnitude < 0.04f;
        }

        void EnsureHandler()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager.CustomMessagingManager == null) return;
            if (handled == manager.CustomMessagingManager) return;
            if (handled != null)
            {
                try { handled.UnregisterNamedMessageHandler(BaitChannel); }
                catch (Exception) { }
            }
            manager.CustomMessagingManager.RegisterNamedMessageHandler(BaitChannel, OnBait);
            handled = manager.CustomMessagingManager;
        }

        void SendBait(StartOfRound round, EnemyAI enemy, BaitSound sound)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || manager.CustomMessagingManager == null || enemy.thisNetworkObject == null) return;
            baitEvents++;
            byte gap = BaitWire.GapTenths(baitEvents);
            AudioClip selected = BaitClip(sound);
            uint hash = selected == null ? 0u : BaitWire.HashName(selected.name);
            BaitWire.Write(packet, round.randomMapSeed, baitEvents, enemy.thisNetworkObject.NetworkObjectId, (byte)sound, gap, manager.ServerTime.Time, hash);
            Logger.LogInfo("CEGA outcome: Uncanny.BaitSent op=bait-" + baitEvents + " stage=sent sound=" + sound + " profile=" + KindOf(enemy));
            foreach (ulong clientId in manager.ConnectedClientsIds)
            {
                if (clientId == manager.LocalClientId) continue;
                FastBufferWriter writer = new FastBufferWriter(packet.Length, Allocator.Temp, packet.Length);
                try
                {
                    writer.WriteBytesSafe(packet, packet.Length, 0);
                    manager.CustomMessagingManager.SendNamedMessage(BaitChannel, clientId, writer, NetworkDelivery.Reliable);
                }
                finally { writer.Dispose(); }
            }
        }

        static void OnBait(ulong sender, FastBufferReader reader)
        {
            if (current == null || NetworkManager.Singleton == null || sender != NetworkManager.ServerClientId) return;
            int available = reader.Length - reader.Position;
            if (available != BaitWire.Size) return;
            byte[] buffer = current.packet;
            reader.ReadBytesSafe(ref buffer, buffer.Length, 0);
            int roundId;
            int eventId;
            ulong objectId;
            byte sound;
            byte gap;
            if (!BaitWire.Read(buffer, out roundId, out eventId, out objectId, out sound, out gap)) return;
            if (!BaitWire.Fresh(BaitWire.ServerTime(buffer), NetworkManager.Singleton.ServerTime.Time)) return;
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.randomMapSeed != roundId) return;
            EnemyAI enemy = FindEnemy(objectId);
            if (enemy == null) return;
            current.EnsureBaitAssets(Time.time);
            AudioClip localClip = current.BaitClip((BaitSound)sound);
            if (localClip == null || BaitWire.HashName(localClip.name) != BaitWire.ClipHash(buffer))
            {
                current.Logger.LogInfo("CEGA outcome: Uncanny.BaitRejected op=bait-" + eventId + " stage=failed reason=catalog_mismatch sound=" + (BaitSound)sound);
                return;
            }
            for (int i = 0; i < current.recentBaitCount; i++) if (current.recentBait[i] == eventId) return;
            current.lastBaitEvent = eventId;
            if (current.recentBaitCount < current.recentBait.Length) current.recentBait[current.recentBaitCount++] = eventId;
            else
            {
                for (int i = 1; i < current.recentBait.Length; i++) current.recentBait[i - 1] = current.recentBait[i];
                current.recentBait[current.recentBait.Length - 1] = eventId;
            }
            current.Logger.LogInfo("CEGA outcome: Uncanny.BaitReceived op=bait-" + eventId + " stage=received sound=" + (BaitSound)sound + " profile=" + KindOf(enemy));
            if (!current.PlayBait(enemy, (BaitSound)sound, Time.time, eventId)) return;
            if ((BaitSound)sound == BaitSound.MeowDouble)
                current.pendingAt = Time.time + Math.Max(0.05f, BaitWire.GapSeconds(gap) - (float)(NetworkManager.Singleton.ServerTime.Time - BaitWire.ServerTime(buffer)));
        }

        static EnemyAI FindEnemy(ulong objectId)
        {
            RoundManager manager = RoundManager.Instance;
            if (manager == null || manager.SpawnedEnemies == null) return null;
            for (int i = 0; i < manager.SpawnedEnemies.Count; i++)
            {
                EnemyAI enemy = manager.SpawnedEnemies[i];
                if (enemy != null && enemy.thisNetworkObject != null && enemy.thisNetworkObject.NetworkObjectId == objectId) return enemy;
            }
            return null;
        }

        BaitSlot Slot(ulong id)
        {
            int free = -1;
            for (int i = 0; i < baitSlots.Length; i++)
            {
                if (baitSlots[i].Live && baitSlots[i].Id == id) return baitSlots[i];
                if (!baitSlots[i].Live && free < 0) free = i;
            }
            BaitSlot created = new BaitSlot();
            if (free >= 0)
            {
                created.Live = true;
                created.Id = id;
                created.Last = -100f;
                baitSlots[free] = created;
            }
            return created;
        }

        void Store(BaitSlot slot)
        {
            for (int i = 0; i < baitSlots.Length; i++)
            {
                if (baitSlots[i].Live && baitSlots[i].Id == slot.Id) baitSlots[i] = slot;
            }
        }

        static EnemyKind KindOf(EnemyAI enemy)
        {
            if (enemy is MaskedPlayerEnemy) return EnemyKind.Masked;
            string name = enemy.GetType().Name;
            if (name == "FlowermanAI") return EnemyKind.Bracken;
            if (name.IndexOf("Faceless", StringComparison.Ordinal) >= 0) return EnemyKind.Faceless;
            if (name.IndexOf("Observer", StringComparison.Ordinal) >= 0 || name.IndexOf("Peeper", StringComparison.Ordinal) >= 0) return EnemyKind.Observer;
            if (name.IndexOf("Hoarder", StringComparison.Ordinal) >= 0) return EnemyKind.Hoarder;
            if (name == "SpringManAI") return EnemyKind.CoilHead;
            if (name == "JesterAI") return EnemyKind.Jester;
            if (name == "MouthDogAI") return EnemyKind.Dog;
            if (name == "ForestGiantAI") return EnemyKind.Keeper;
            switch (name)
            {
                case "DressGirlAI": return EnemyKind.GhostGirl;
                case "NutcrackerEnemyAI": return EnemyKind.Nutcracker;
                case "CentipedeAI": return EnemyKind.SnareFlea;
                case "SandSpiderAI": return EnemyKind.Spider;
                case "CrawlerAI": return EnemyKind.Thumper;
                case "BaboonBirdAI": return EnemyKind.BaboonHawk;
                case "ButlerEnemyAI": return EnemyKind.Butler;
                case "CaveDwellerAI": return EnemyKind.Maneater;
                case "BushWolfEnemy": return EnemyKind.KidnapperFox;
            }
            return EnemyKind.Other;
        }

        static float Nearest(EnemyAI enemy, out PlayerControllerB player)
        {
            player = null;
            float best = 999f;
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return best;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB candidate = round.allPlayerScripts[i];
                if (candidate == null || candidate.isPlayerDead || !candidate.isPlayerControlled) continue;
                float distance = Vector3.Distance(enemy.transform.position, candidate.transform.position);
                if (distance >= best) continue;
                best = distance;
                player = candidate;
            }
            return best;
        }

        bool CatNear(Vector3 position)
        {
            for (int i = 0; i < catCount; i++)
            {
                if (cats[i] == null) continue;
                if (Vector3.Distance(cats[i].position, position) <= 12f) return true;
            }
            return false;
        }

        static bool Playing(AudioSource source)
        {
            return source != null && source.isPlaying;
        }

        static bool VoicePlaying(EnemyAI enemy)
        {
            if (enemy == null) return false;
            Transform child = enemy.transform.Find("CEGA Creature Voice");
            if (child == null) return false;
            AudioSource source = child.GetComponent<AudioSource>();
            return source != null && source.isPlaying;
        }

        int VoiceSlot(AudioSource source)
        {
            if (voices == null || source == null) return -1;
            for (int i = 0; i < voices.Length; i++) if (voices[i] == source) return i;
            return -1;
        }

        void RememberBait(int id, float until)
        {
            if (baitMarks == null || id == 0) return;
            int free = -1;
            for (int i = 0; i < baitMarks.Length; i++)
            {
                if (baitMarks[i] == id) { baitMarkUntil[i] = until; return; }
                if (baitMarks[i] == 0 && free < 0) free = i;
            }
            if (free >= 0) { baitMarks[free] = id; baitMarkUntil[free] = until; }
        }

        AudioSource FreeVoice()
        {
            ReclaimIdle();
            AudioSource free = FindFree();
            if (free == null) { RepairVoices(); free = FindFree(); }
            if (free != null)
            {
                free.spatialBlend = 1f;
                free.panStereo = 0f;
                free.pitch = 1f;
            }
            return free;
        }

        AudioSource FindFree()
        {
            if (voices == null) return null;
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i] == null || voices[i] == pendingSource) continue;
                bool held = leases != null && leases.Held(i);
                string state = HorrorScale.SlotState(true, voices[i].gameObject.activeInHierarchy, voices[i].enabled, voices[i].isPlaying, held, false, false);
                if (state == "Free") return voices[i];
            }
            return null;
        }

        void ReclaimIdle()
        {
            if (leases == null || voices == null) return;
            for (int i = 0; i < voices.Length; i++)
            {
                if (!leases.Held(i) || voices[i] == null || leases.Generation[i] != audioGeneration) continue;
                bool expired = leases.Deadline[i] > 0f && Time.time > leases.Deadline[i] && voices[i] != pulseSource && voices[i] != pendingSource;
                if (expired) leases.ReleaseIdle(i, audioGeneration);
            }
        }

        int rigRepairs;
        float nextRigRepair;

        void RepairVoices()
        {
            if (voices == null) return;
            if (rig == null)
            {
                if (rigRepairs >= 3 || Time.time < nextRigRepair) return;
                nextRigRepair = Time.time + 5f;
                rigRepairs++;
                audioGeneration++;
                if (leases != null) leases.Cancel(true);
                if (voices != null)
                {
                    for (int i = 0; i < voices.Length; i++)
                    {
                        if (voices[i] != null) voices[i].Stop();
                    }
                }
                BuildRig();
                return;
            }
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i] != null) continue;
                GameObject child = new GameObject("CEGA Uncanny Voice");
                child.transform.SetParent(rig.transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2f;
                source.maxDistance = 18f;
                source.dopplerLevel = 0f;
                voices[i] = source;
                if (leases != null && leases.Generation[i] == audioGeneration) leases.ReleaseIdle(i, audioGeneration);
            }
        }

        string PoolReason()
        {
            int present = 0;
            if (voices != null) for (int i = 0; i < voices.Length; i++) if (voices[i] != null) present++;
            return present == 0 ? "pool_unavailable" : "pool_exhausted";
        }

        static void Play(AudioSource source, AudioClip clip, float volume, bool bait)
        {
            PlaySpatial(source, clip, volume, bait, 1f, 0f, 1f);
        }

        static void PlaySpatial(AudioSource source, AudioClip clip, float volume, bool bait, float blend, float pan, float pitch)
        {
            if (source == null || clip == null) return;
            if (volume < 0f) volume = 0f;
            if (bait && volume > 1f) volume = 1f;
            source.spatialBlend = blend;
            source.panStereo = pan;
            source.pitch = pitch;
            source.volume = volume;
            source.PlayOneShot(clip, 1f);
        }

        bool HorrorReady(int group)
        {
            return horrorClips[group] != null && horrorClips[group].Length > 0;
        }

        AudioClip PickHorrorClip(int group)
        {
            if (!HorrorReady(group)) return null;
            AudioClip[] clips = horrorClips[group];
            int last = lastHorrorClip[group];
            int index = clips.Length == 1 ? 0 : NextRoll() % (last < 0 ? clips.Length : clips.Length - 1);
            if (clips.Length > 1 && last >= 0 && index >= last) index++;
            lastHorrorClip[group] = index;
            return clips[index];
        }

        void BuildHorrorSounds()
        {
            string[][] names = new string[][] {
                new string[] { "GirlLaugh_01", "GirlLaugh_02", "GirlLaugh_05" },
                new string[] { "PossessedLaugh_01" },
                new string[] { "GirlCrying_01", "GirlCrying_02", "GirlCrying_03", "GirlCrying_04" },
                new string[] { "Knocking_01" },
                new string[] { "MetalScrape_01", "MetalScrape_03", "MetalScrape_07" }
            };
            for (int group = 0; group < names.Length; group++)
            {
                var loaded = new System.Collections.Generic.List<AudioClip>();
                foreach (string name in names[group])
                {
                    try
                    {
                        using (var stream = typeof(UncannyPlugin).Assembly.GetManifestResourceStream("CEGA.Horror." + name + ".wav"))
                        {
                            if (stream == null) throw new System.IO.InvalidDataException("resource_missing");
                            using (var reader = new System.IO.BinaryReader(stream))
                            {
                                if (reader.ReadUInt32() != 0x46464952) throw new System.IO.InvalidDataException("RIFF");
                                reader.ReadUInt32();
                                if (reader.ReadUInt32() != 0x45564157) throw new System.IO.InvalidDataException("WAVE");
                                int rate = 0; int channels = 0; int bits = 0; int format = 0;
                                byte[] data = null;
                                while (stream.Position + 8 <= stream.Length)
                                {
                                    uint tag = reader.ReadUInt32();
                                    uint size = reader.ReadUInt32();
                                    long end = stream.Position + size;
                                    if (end > stream.Length) throw new System.IO.InvalidDataException("chunk");
                                    if (tag == 0x20746d66 && size >= 16)
                                    {
                                        format = reader.ReadUInt16(); channels = reader.ReadUInt16();
                                        rate = reader.ReadInt32(); reader.ReadUInt32(); reader.ReadUInt16(); bits = reader.ReadUInt16();
                                    }
                                    else if (tag == 0x61746164 && size <= 4000000) data = reader.ReadBytes((int)size);
                                    stream.Position = Math.Min(stream.Length, end + (size & 1));
                                }
                                if (format != 1 || (channels != 1 && channels != 2) || bits != 16 || rate != 44100 || data == null || data.Length == 0 || data.Length % (2 * channels) != 0)
                                    throw new System.IO.InvalidDataException("PCM16 mono/stereo 44100 required");
                                bool stereoKnock = group == HorrorEvents.Knocking - HorrorEvents.GirlLaugh;
                                if (stereoKnock && channels != 2) throw new System.IO.InvalidDataException("Knocking requires stereo");
                                int outputChannels = stereoKnock ? 2 : 1;
                                float[] samples = new float[data.Length / (2 * channels)];
                                for (int i = 0; i < samples.Length; i++)
                                {
                                    float sum = 0f;
                                    for (int c = 0; c < channels; c++)
                                    {
                                        int offset = 2 * (i * channels + c);
                                        sum += unchecked((short)(data[offset] | (data[offset+1] << 8))) / 32768f;
                                    }
                                    samples[i] = sum / channels;
                                }
                                if (stereoKnock)
                                {
                                    samples = new float[data.Length / 2];
                                    for (int i = 0; i < samples.Length; i++) samples[i] = unchecked((short)(data[2*i] | (data[2*i+1] << 8))) / 32768f;
                                }
                                AudioClip clip = AudioClip.Create(name, samples.Length / outputChannels, outputChannels, rate, false);
                                if (clip == null) throw new InvalidOperationException("clip_create");
                                if (!clip.SetData(samples, 0)) { Destroy(clip); throw new InvalidOperationException("clip_data"); }
                                loaded.Add(clip);
                            }
                        }
                    }
                    catch (Exception ex) { Logger.LogWarning("CEGA horror asset " + name + ": " + ex.Message); }
                }
                horrorClips[group] = loaded.ToArray();
                Logger.LogInfo("CEGA horror group " + group + " loaded=" + loaded.Count + "/" + names[group].Length);
            }
        }

        void BuildRig()
        {
            rig = new GameObject("CEGA Uncanny");
            DontDestroyOnLoad(rig);
            voices = new AudioSource[4];
            leasePlaying = new bool[voices.Length];
            leasePresent = new bool[voices.Length];
            for (int i = 0; i < voices.Length; i++)
            {
                GameObject child = new GameObject("CEGA Uncanny Voice");
                child.transform.SetParent(rig.transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2f;
                source.maxDistance = 18f;
                source.dopplerLevel = 0f;
                voices[i] = source;
            }
            leases = new AudioLeaseBook(voices.Length);
            baitMarks = new int[8];
            baitMarkUntil = new float[8];

        }

        int NextRoll()
        {
            roll = roll * 1103515245 + 12345;
            if (roll == int.MinValue) roll = 1;
            if (roll < 0) roll = -roll;
            return roll;
        }

        static int Bucket(string name)
        {
            int bucket = 0;
            for (int i = 0; i < name.Length; i++) bucket = (bucket * 31 + name[i]) & 15;
            return bucket;
        }

        static void NotedDamage(PlayerControllerB __instance)
        {
            UncannyDamage.Note(__instance);
        }

        static void FloorChanged()
        {
            if (current != null) current.book.ClearRoutes();
        }
    }

    static class UncannyDamage
    {
        public static float Last = -1f;

        public static void Note(PlayerControllerB player)
        {
            if (player == null || player.playersManager == null) return;
            if (player != player.playersManager.localPlayerController) return;
            Last = Time.time;
        }
    }
}
