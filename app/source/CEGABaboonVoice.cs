using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Dissonance;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace CEGACompany
{
    [BepInPlugin("cega.company.baboonvoice", "CEGA Baboon Voice", "1.0.3")]
    public sealed class BaboonVoice : BaseUnityPlugin
    {
        const int AggressiveCalm = 0;

        struct Heard
        {
            internal ulong Id;
            internal float Loudness;
            internal Vector3 At;
        }

        sealed class Mind
        {
            internal BaboonFear Fear;
            internal bool HasThreat;
            internal Vector3 Threat;
            internal ulong ThreatId;
            internal BaboonPace Pace;
            internal float NextRoute;
            internal Vector3 Goal;
            internal bool HasGoal;
            internal bool Entered;
            internal bool InRange;
        }

        static BaboonVoice current;
        static Harmony harmony;
        static MethodInfo stopFocus;
        static MethodInfo setAggressive;
        static readonly object[] calmMode = { AggressiveCalm };
        static readonly List<BaboonBirdAI> birds = new List<BaboonBirdAI>();
        static readonly List<BaboonBirdAI> drop = new List<BaboonBirdAI>();
        static readonly Dictionary<BaboonBirdAI, Mind> minds = new Dictionary<BaboonBirdAI, Mind>();
        static readonly Dictionary<BaboonBirdAI, int> packs = new Dictionary<BaboonBirdAI, int>();
        static readonly List<Heard> heard = new List<Heard>(8);
        static readonly Dictionary<ulong, float> smoothed = new Dictionary<ulong, float>();
        static readonly float[] scores = new float[32];
        static float nextVoice;
        static float nextPack;
        static float nextReport;
        static bool wasEnabled;
        static int pathRequests;
        static int pathFailures;
        static float nextRouteNote;
        static int moodChanges;
        static ManualLogSource log;
        ConfigEntry<bool> enabledFear;
        ConfigEntry<float> maxDistance;
        ConfigEntry<float> packRadius;
        ConfigEntry<float> resistance;
        ConfigEntry<float> sensitivity;
        ConfigEntry<float> noiseFloor;
        ConfigEntry<float> hesitationEnter;
        ConfigEntry<float> retreatEnter;
        ConfigEntry<float> panicEnter;
        ConfigEntry<float> hesitationExit;
        ConfigEntry<float> retreatExit;
        ConfigEntry<float> panicExit;
        ConfigEntry<float> memory;
        ConfigEntry<float> rise;
        ConfigEntry<float> decay;
        ConfigEntry<float> updateInterval;
        ConfigEntry<float> packRefresh;
        bool warnedTuning;

        void Awake()
        {
            current = this;
            log = Logger;
            enabledFear = Bind("Enabled", true, "Shouting can make a nearby baboon hawk hesitate, retreat, or panic.");
            maxDistance = Bind("MaxVoiceDistance", BaboonFearMath.DefaultDistance, "Metres. Voice beyond this does not raise fear.");
            packRadius = Bind("PackDetectionRadius", 15f, "Metres used to count living baboon hawks around one bird.");
            resistance = Bind("PackResistance", BaboonFearMath.DefaultResistance, "How much each extra baboon hawk weakens a shout.");
            sensitivity = Bind("VoiceSensitivity", 1f, "Scales a normalised voice level. 1 leaves the signal unchanged.");
            noiseFloor = Bind("VoiceNoiseFloor", 0f, "Normalised amplitude ignored as background. 0 until measured.");
            hesitationEnter = Bind("HesitationThreshold", BaboonFearMath.HesitationEnter, "Fear needed to slow a baboon.");
            retreatEnter = Bind("RetreatThreshold", BaboonFearMath.RetreatEnter, "Fear needed to break off and step away.");
            panicEnter = Bind("PanicThreshold", BaboonFearMath.PanicEnter, "Fear needed to run farther from the voice.");
            hesitationExit = Bind("HesitationExitThreshold", BaboonFearMath.HesitationExit, "Fear must fall below this to leave hesitation.");
            retreatExit = Bind("RetreatExitThreshold", BaboonFearMath.RetreatExit, "Fear must fall below this to leave retreat.");
            panicExit = Bind("PanicExitThreshold", BaboonFearMath.PanicExit, "Fear must fall below this to leave panic.");
            memory = Bind("FearMemorySeconds", BaboonFearMath.MemorySeconds, "Seconds a shout is remembered after it stops.");
            rise = Bind("FearRisePerSecond", BaboonFearMath.RisePerSecond, "How fast fear rises toward the current shout.");
            decay = Bind("FearDecayPerSecond", BaboonFearMath.DecayPerSecond, "How fast fear falls after the memory window.");
            updateInterval = Bind("UpdateInterval", 0.2f, "Seconds between voice samples.");
            packRefresh = Bind("PackRefreshInterval", 1f, "Seconds between pack counts.");
            stopFocus = AccessTools.Method(typeof(BaboonBirdAI), "StopFocusingThreat");
            setAggressive = AccessTools.Method(typeof(BaboonBirdAI), "SetAggressiveMode", new[] { typeof(int) });
            harmony = new Harmony("cega.company.baboonvoice");
            harmony.Patch(AccessTools.Method(typeof(BaboonBirdAI), "DoAIInterval"), postfix: new HarmonyMethod(typeof(BaboonVoice), "AfterInterval"));
            MethodInfo end = AccessTools.Method(typeof(StartOfRound), "EndOfGame");
            if (end != null) harmony.Patch(end, postfix: new HarmonyMethod(typeof(BaboonVoice), "AfterRound"));
            MethodInfo gone = AccessTools.Method(typeof(EnemyAI), "OnDestroy");
            if (gone != null) harmony.Patch(gone, postfix: new HarmonyMethod(typeof(BaboonVoice), "AfterEnemyGone"));
            MethodInfo owner = AccessTools.Method(typeof(EnemyAI), "ChangeOwnershipOfEnemy");
            if (owner != null) harmony.Patch(owner, postfix: new HarmonyMethod(typeof(BaboonVoice), "AfterOwner"));
            Logger.LogInfo("Baboon hawks fear a loud nearby voice. A larger pack resists. The vanilla fear used for scrap is left alone.");
        }

        ConfigEntry<T> Bind<T>(string key, T value, string hint)
        {
            return Config.Bind("BaboonVoiceIntimidation", key, value, hint);
        }

        void OnDestroy()
        {
            ReleaseAll();
            if (harmony != null) harmony.UnpatchSelf();
            harmony = null;
            if (current == this) current = null;
            log = null;
        }

        void Update()
        {
            bool enabled = enabledFear != null && enabledFear.Value;
            if (wasEnabled && !enabled) ReleaseAll();
            wasEnabled = enabled;
            if (!enabled) return;
            float now = Time.time;
            BaboonVoiceTuning tuning = Tuning();
            if (now >= nextPack)
            {
                nextPack = now + tuning.PackRefresh;
                RefreshPacks(tuning.PackRadius);
            }
            if (now < nextVoice) return;
            float dt = BaboonFearMath.Step(nextVoice <= 0f ? tuning.UpdateInterval : now - nextVoice + tuning.UpdateInterval);
            nextVoice = now + tuning.UpdateInterval;
            TickFear(dt, tuning);
            if (now >= nextReport)
            {
                nextReport = now + 30f;
                if (log != null) log.LogInfo("CEGA outcome: Baboon.VoiceWindow op=baboon-window stage=aggregate attempts=" + pathRequests.ToString() + " pack=" + minds.Count.ToString() + " gate=voice");
            }
        }

        BaboonVoiceTuning Tuning()
        {
            BaboonVoiceTuning raw = BaboonVoiceTuning.Stock();
            raw.MaxDistance = Value(maxDistance, raw.MaxDistance);
            raw.PackRadius = Value(packRadius, raw.PackRadius);
            raw.Resistance = Value(resistance, raw.Resistance);
            raw.Sensitivity = Value(sensitivity, raw.Sensitivity);
            raw.NoiseFloor = Value(noiseFloor, raw.NoiseFloor);
            raw.Memory = Value(memory, raw.Memory);
            raw.Rise = Value(rise, raw.Rise);
            raw.Decay = Value(decay, raw.Decay);
            raw.UpdateInterval = Value(updateInterval, raw.UpdateInterval);
            raw.PackRefresh = Value(packRefresh, raw.PackRefresh);
            raw.Bands.HesitationEnter = Value(hesitationEnter, raw.Bands.HesitationEnter);
            raw.Bands.RetreatEnter = Value(retreatEnter, raw.Bands.RetreatEnter);
            raw.Bands.PanicEnter = Value(panicEnter, raw.Bands.PanicEnter);
            raw.Bands.HesitationExit = Value(hesitationExit, raw.Bands.HesitationExit);
            raw.Bands.RetreatExit = Value(retreatExit, raw.Bands.RetreatExit);
            raw.Bands.PanicExit = Value(panicExit, raw.Bands.PanicExit);
            bool replaced;
            BaboonVoiceTuning safe = BaboonFearMath.Sanitize(raw, out replaced);
            if (replaced && !warnedTuning)
            {
                warnedTuning = true;
                if (log != null) log.LogWarning("Baboon voice config was outside the safe set. Stock values are used until it is fixed.");
            }
            if (!replaced) warnedTuning = false;
            return safe;
        }

        static float Value(ConfigEntry<float> entry, float fallback)
        {
            return entry == null ? fallback : entry.Value;
        }

        static void RefreshPacks(float radius)
        {
            birds.Clear();
            RoundManager round = RoundManager.Instance;
            if (round != null && round.SpawnedEnemies != null)
            {
                for (int i = 0; i < round.SpawnedEnemies.Count; i++)
                {
                    BaboonBirdAI bird = round.SpawnedEnemies[i] as BaboonBirdAI;
                    if (bird != null && !bird.isEnemyDead) birds.Add(bird);
                }
            }
            if (float.IsNaN(radius) || radius < 1f) radius = 15f;
            float radiusSqr = radius * radius;
            packs.Clear();
            for (int i = 0; i < birds.Count; i++)
            {
                int count = 0;
                Vector3 at = birds[i].transform.position;
                for (int j = 0; j < birds.Count; j++)
                {
                    if ((birds[j].transform.position - at).sqrMagnitude <= radiusSqr) count++;
                }
                packs[birds[i]] = count < 1 ? 1 : count;
            }
            drop.Clear();
            foreach (KeyValuePair<BaboonBirdAI, Mind> pair in minds)
            {
                if (pair.Key == null || pair.Key.isEnemyDead || !packs.ContainsKey(pair.Key)) drop.Add(pair.Key);
            }
            for (int i = 0; i < drop.Count; i++) Forget(drop[i]);
        }

        static void TickFear(float dt, BaboonVoiceTuning tuning)
        {
            Hear(dt, tuning);
            for (int i = 0; i < birds.Count; i++)
            {
                BaboonBirdAI bird = birds[i];
                if (bird == null || bird.isEnemyDead) continue;
                if (!bird.IsOwner)
                {
                    ReleasePace(bird);
                    continue;
                }
                int pack;
                if (!packs.TryGetValue(bird, out pack)) pack = 1;
                Mind mind;
                if (!minds.TryGetValue(bird, out mind))
                {
                    mind = new Mind();
                    minds.Add(bird, mind);
                }
                int previous = -1;
                for (int v = 0; v < heard.Count && v < scores.Length; v++)
                {
                    if (heard[v].Id == mind.ThreatId) previous = v;
                    float distance = Vector3.Distance(bird.transform.position, heard[v].At);
                    scores[v] = BaboonFearMath.Target(heard[v].Loudness, distance, pack, tuning.Resistance, tuning.MaxDistance);
                }
                int chosen = BaboonFearMath.Best(scores, heard.Count < scores.Length ? heard.Count : scores.Length, previous);
                float target = 0f;
                bool signal = chosen >= 0;
                if (signal)
                {
                    target = scores[chosen];
                    mind.Threat = heard[chosen].At;
                    mind.ThreatId = heard[chosen].Id;
                    mind.HasThreat = target > 0.0001f;
                    mind.InRange = Vector3.Distance(bird.transform.position, heard[chosen].At) <= tuning.MaxDistance;
                }
                BaboonMood before = mind.Fear.Mood;
                BaboonFearMath.Advance(ref mind.Fear, target, dt, tuning.Rise, tuning.Decay, tuning.Memory, tuning.Bands);
                if (mind.Fear.Mood == BaboonMood.Vanilla) mind.HasThreat = false;
                if (before != mind.Fear.Mood)
                {
                    moodChanges++;
                    if (before != mind.Fear.Mood && (mind.Fear.Mood == BaboonMood.Retreat || mind.Fear.Mood == BaboonMood.Panic)) mind.Entered = true;
                    if (log != null) log.LogInfo("CEGA outcome: Baboon.MoodChanged op=baboon-" + i.ToString() + " stage=" + mind.Fear.Mood.ToString() + " pack=" + pack.ToString());
                }
            }
        }

        static void Hear(float dt, BaboonVoiceTuning tuning)
        {
            heard.Clear();
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.voiceChatModule == null || round.allPlayerScripts == null || !round.voiceChatModule.IsNetworkInitialized) return;
            foreach (VoicePlayerState voice in round.voiceChatModule.Players)
            {
                if (voice == null || !voice.IsSpeaking) continue;
                PlayerControllerB player = null;
                int matches = 0;
                for (int i = 0; i < round.allPlayerScripts.Length; i++)
                {
                    PlayerControllerB candidate = round.allPlayerScripts[i];
                    if (candidate == null || !ReferenceEquals(candidate.voicePlayerState, voice)) continue;
                    player = candidate;
                    matches++;
                }
                if (matches != 1 || player == null || player.isPlayerDead || !player.isPlayerControlled || player.speakingToWalkieTalkie) continue;
                float level = BaboonFearMath.Normalize(voice.Amplitude, tuning.NoiseFloor, tuning.Sensitivity);
                float previous;
                if (!smoothed.TryGetValue(player.playerClientId, out previous)) previous = 0f;
                level = BaboonFearMath.Smooth(previous, level, dt);
                smoothed[player.playerClientId] = level;
                if (level <= 0.0001f) continue;
                Heard item = new Heard();
                item.Id = player.playerClientId;
                item.Loudness = level;
                item.At = player.transform.position;
                heard.Add(item);
            }
        }

        static void Apply(BaboonBirdAI bird, Mind mind, float now, bool entered)
        {
            NavMeshAgent agent = bird.agent;
            bool slow = mind.Fear.Mood == BaboonMood.Hesitation;
            bool flee = mind.Fear.Mood == BaboonMood.Retreat || mind.Fear.Mood == BaboonMood.Panic;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                float speed = mind.Pace.Next(agent.speed, slow);
                if (mind.Pace.Held || !slow) agent.speed = speed;
            }
            else if (!slow) mind.Pace.Held = false;
            if (!flee)
            {
                mind.HasGoal = false;
                return;
            }
            if (entered || bird.focusingOnThreat)
            {
                if (stopFocus != null) stopFocus.Invoke(bird, null);
                if (setAggressive != null) setAggressive.Invoke(bird, calmMode);
            }
            if (!mind.HasThreat || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            Vector3 away = bird.transform.position - mind.Threat;
            away.y = 0f;
            if (away.sqrMagnitude < 0.25f) away = -bird.transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) return;
            float step = mind.Fear.Mood == BaboonMood.Panic ? 14f : 8f;
            Vector3 desired = bird.transform.position + away.normalized * step;
            float moved = mind.HasGoal ? (desired - mind.Goal).sqrMagnitude : 100f;
            if (!BaboonFearMath.Due(now, mind.NextRoute, moved, entered)) return;
            mind.NextRoute = now + 0.5f;
            if (!Aim(agent, bird, mind, bird.transform.position, desired, away))
            {
                mind.NextRoute = now + 1f;
                if (log != null && now >= nextRouteNote)
                {
                    nextRouteNote = now + 10f;
                    log.LogInfo("CEGA outcome: Baboon.RouteResult op=baboon-route stage=failed reason=path_unreachable attempts=" + pathFailures.ToString());
                }
                return;
            }
            mind.Goal = desired;
            mind.HasGoal = true;
        }

        static bool Aim(NavMeshAgent agent, BaboonBirdAI bird, Mind mind, Vector3 from, Vector3 desired, Vector3 away)
        {
            Vector3 side = Vector3.Cross(Vector3.up, away.normalized);
            Vector3[] options = new Vector3[] { desired, from + side * 8f, from - side * 8f };
            int mask = agent.areaMask;
            for (int i = 0; i < options.Length; i++)
            {
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(options[i], out hit, 2f, mask)) continue;
                pathRequests++;
                if (agent.SetDestination(hit.position))
                {
                    string reason = BaboonFearMath.PathRead(agent.pathPending, (int)agent.pathStatus, agent.velocity.sqrMagnitude > 0.01f);
                    if (log != null) log.LogInfo("CEGA outcome: Baboon.MovementResult op=baboon-route stage=" + reason + " reason=" + BaboonFearMath.Movement(mind.HasThreat, mind.InRange, mind.Fear.Mood == BaboonMood.Retreat || mind.Fear.Mood == BaboonMood.Panic, bird.IsOwner, agent.isOnNavMesh, true, reason == "moved"));
                    return true;
                }
                pathFailures++;
            }
            pathFailures++;
            return false;
        }

        static void AfterInterval(BaboonBirdAI __instance)
        {
            if (current == null || current.enabledFear == null || !current.enabledFear.Value || __instance == null || !__instance.IsOwner) return;
            Mind mind;
            if (!minds.TryGetValue(__instance, out mind)) return;
            bool entered = mind.Entered;
            mind.Entered = false;
            Apply(__instance, mind, Time.time, entered);
        }

        static void AfterRound()
        {
            ReleaseAll();
        }

        static void AfterEnemyGone(EnemyAI __instance)
        {
            BaboonBirdAI bird = __instance as BaboonBirdAI;
            if (bird != null) Forget(bird);
        }

        static void AfterOwner(EnemyAI __instance)
        {
            BaboonBirdAI bird = __instance as BaboonBirdAI;
            if (bird == null) return;
            ReleasePace(bird);
            minds.Remove(bird);
        }

        static void Forget(BaboonBirdAI bird)
        {
            ReleasePace(bird);
            minds.Remove(bird);
            packs.Remove(bird);
        }

        static void ReleasePace(BaboonBirdAI bird)
        {
            if (bird == null) return;
            Mind mind;
            if (!minds.TryGetValue(bird, out mind) || !mind.Pace.Held) return;
            NavMeshAgent agent = bird.agent;
            if (agent != null && agent.enabled)
            {
                float restored = mind.Pace.Next(agent.speed, false);
                agent.speed = restored;
            }
            else mind.Pace.Held = false;
        }

        static void ReleaseAll()
        {
            drop.Clear();
            foreach (KeyValuePair<BaboonBirdAI, Mind> pair in minds) drop.Add(pair.Key);
            for (int i = 0; i < drop.Count; i++) ReleasePace(drop[i]);
            minds.Clear();
            packs.Clear();
            birds.Clear();
            heard.Clear();
            smoothed.Clear();
            nextVoice = 0f;
            nextPack = 0f;
        }
    }
}
