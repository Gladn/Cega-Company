using System.Collections.Generic;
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
    [BepInPlugin("cega.company.baboonvoice", "CEGA Baboon Voice", "1.0.0")]
    public sealed class BaboonVoice : BaseUnityPlugin
    {
        static BaboonVoice current;
        static readonly List<BaboonBirdAI> birds = new List<BaboonBirdAI>();
        static readonly Dictionary<BaboonBirdAI, BaboonFear> fears = new Dictionary<BaboonBirdAI, BaboonFear>();
        static readonly Dictionary<BaboonBirdAI, int> packs = new Dictionary<BaboonBirdAI, int>();
        static readonly Dictionary<BaboonBirdAI, Vector3> speakers = new Dictionary<BaboonBirdAI, Vector3>();
        static float nextVoice;
        static float nextPack;
        static ManualLogSource log;
        ConfigEntry<bool> enabledFear;
        ConfigEntry<float> maxDistance;
        ConfigEntry<float> packRadius;
        ConfigEntry<float> resistance;

        void Awake()
        {
            current = this;
            log = Logger;
            enabledFear = Config.Bind("BaboonVoiceIntimidation", "Enabled", true, "Shouting can make a nearby baboon hawk hesitate, retreat, or panic.");
            maxDistance = Config.Bind("BaboonVoiceIntimidation", "MaxVoiceDistance", BaboonFearMath.DefaultDistance, "Metres. Voice beyond this does not raise fear.");
            packRadius = Config.Bind("BaboonVoiceIntimidation", "PackDetectionRadius", 15f, "Metres used to count living baboon hawks around one bird.");
            resistance = Config.Bind("BaboonVoiceIntimidation", "PackResistance", BaboonFearMath.DefaultResistance, "How much each extra baboon hawk weakens a shout.");
            Harmony harmony = new Harmony("cega.company.baboonvoice");
            harmony.Patch(AccessTools.Method(typeof(BaboonBirdAI), "DoAIInterval"), postfix: new HarmonyMethod(typeof(BaboonVoice), "AfterInterval"));
            Logger.LogInfo("Baboon hawks fear a loud nearby voice. A larger pack resists. The vanilla fear used for scrap is left alone.");
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            birds.Clear();
            fears.Clear();
            packs.Clear();
            speakers.Clear();
        }

        void Update()
        {
            if (enabledFear == null || !enabledFear.Value)
            {
                fears.Clear();
                speakers.Clear();
                return;
            }
            float now = Time.time;
            if (now >= nextPack)
            {
                nextPack = now + 1f;
                RefreshPacks();
            }
            if (now < nextVoice) return;
            nextVoice = now + 0.2f;
            TickFear(0.2f);
        }

        static void RefreshPacks()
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
            float radius = current == null || current.packRadius == null ? 15f : current.packRadius.Value;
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
        }

        static void TickFear(float dt)
        {
            float reach = current == null || current.maxDistance == null ? BaboonFearMath.DefaultDistance : current.maxDistance.Value;
            float resist = current == null || current.resistance == null ? BaboonFearMath.DefaultResistance : current.resistance.Value;
            for (int i = 0; i < birds.Count; i++)
            {
                BaboonBirdAI bird = birds[i];
                if (bird == null || bird.isEnemyDead) continue;
                int pack;
                if (!packs.TryGetValue(bird, out pack)) pack = 1;
                float loudness;
                Vector3 speaker;
                bool heard = Loudest(bird.transform.position, reach, out loudness, out speaker);
                float distance = heard ? Vector3.Distance(bird.transform.position, speaker) : reach;
                float target = heard ? BaboonFearMath.Target(loudness, distance, pack, resist, reach) : 0f;
                BaboonFear fear;
                if (!fears.TryGetValue(bird, out fear)) fear = new BaboonFear();
                BaboonMood before = fear.Mood;
                BaboonFearMath.Advance(ref fear, target, dt, BaboonFearMath.RisePerSecond, BaboonFearMath.DecayPerSecond, BaboonFearMath.MemorySeconds);
                fears[bird] = fear;
                if (heard) speakers[bird] = speaker;
                else speakers.Remove(bird);
                if (before != fear.Mood && log != null) log.LogInfo("Baboon voice mood " + before + " -> " + fear.Mood + " fear=" + fear.Level.ToString("0.00") + " pack=" + pack);
                if (bird.IsOwner) Steer(bird, fear, heard, speaker);
            }
        }

        static bool Loudest(Vector3 bird, float reach, out float loudness, out Vector3 speaker)
        {
            loudness = 0f;
            speaker = bird;
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.voiceChatModule == null || round.allPlayerScripts == null || !round.voiceChatModule.IsNetworkInitialized) return false;
            float best = 0f;
            Vector3 bestAt = bird;
            bool found = false;
            float reachSqr = reach * reach;
            foreach (VoicePlayerState voice in round.voiceChatModule.Players)
            {
                if (voice == null || !voice.IsSpeaking) continue;
                float level = voice.Amplitude;
                if (float.IsNaN(level) || float.IsInfinity(level) || level <= best) continue;
                PlayerControllerB player = PlayerNamed(round, voice.Name);
                if (player == null || player.isPlayerDead || !player.isPlayerControlled) continue;
                Vector3 at = player.transform.position;
                if ((at - bird).sqrMagnitude > reachSqr) continue;
                best = level > 1f ? 1f : level;
                bestAt = at;
                found = true;
            }
            if (!found) return false;
            loudness = best;
            speaker = bestAt;
            return true;
        }

        static PlayerControllerB PlayerNamed(StartOfRound round, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (player != null && string.Equals(player.playerUsername, name, System.StringComparison.OrdinalIgnoreCase)) return player;
            }
            return null;
        }

        static void Apply(BaboonBirdAI bird, BaboonFear fear, bool heard, Vector3 speaker)
        {
            NavMeshAgent agent = bird.agent;
            if (agent == null || !agent.isOnNavMesh) return;
            if (fear.Mood == BaboonMood.Hesitation && agent.speed > 0.1f) agent.speed *= 0.7f;
            Steer(bird, fear, heard, speaker);
        }

        static void Steer(BaboonBirdAI bird, BaboonFear fear, bool heard, Vector3 speaker)
        {
            NavMeshAgent agent = bird.agent;
            if (agent == null || !agent.isOnNavMesh) return;
            if (fear.Mood != BaboonMood.Retreat && fear.Mood != BaboonMood.Panic) return;
            if (!heard) return;
            Vector3 away = bird.transform.position - speaker;
            if (away.sqrMagnitude < 0.25f) away = -bird.transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) return;
            float step = fear.Mood == BaboonMood.Panic ? 14f : 8f;
            agent.SetDestination(bird.transform.position + away.normalized * step);
        }

        static void AfterInterval(BaboonBirdAI __instance)
        {
            if (current == null || current.enabledFear == null || !current.enabledFear.Value || __instance == null) return;
            BaboonFear fear;
            if (!fears.TryGetValue(__instance, out fear) || !__instance.IsOwner) return;
            Vector3 speaker;
            bool heard = speakers.TryGetValue(__instance, out speaker);
            Apply(__instance, fear, heard, speaker);
        }
    }
}
