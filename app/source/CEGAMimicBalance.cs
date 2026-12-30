using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.mimicbalance", "CEGA Mimic Balance", "1.7.22")]
    [BepInDependency("me.swipez.melonloader.morecompany", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("ALAN_TEAM.SkinwalkersCompat", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("Slayer6409.NightOfTheLivingMimic", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class MimicBalance : BaseUnityPlugin
    {
        public static bool HasCrewEcho(ulong clientId)
        {
            var manager = Unity.Netcode.NetworkManager.Singleton;
            float[] pcm; int frequency;
            return manager != null && manager.IsListening && VoiceLibrary.CrewEcho(clientId, manager.IsServer, out pcm, out frequency);
        }

        public static AudioClip CreateCrewEcho(ulong clientId)
        {
            var manager = Unity.Netcode.NetworkManager.Singleton;
            float[] pcm; int frequency;
            if (manager == null || !manager.IsListening || !VoiceLibrary.CrewEcho(clientId, manager.IsServer, out pcm, out frequency)) return null;
            var clip = AudioClip.Create("cega-crew-echo", pcm.Length, 1, frequency, false);
            if (clip == null) return null;
            if (clip.SetData(pcm, 0)) return clip;
            UnityEngine.Object.Destroy(clip);
            return null;
        }
        private static ConfigEntry<bool> addNaturalMasked;
        private static ConfigEntry<int> maskedWeight;
        private static ConfigEntry<int> naturalLimit;
        internal static int CarryChancePercent = 60;
        private static FieldInfo aiField;
        private static FieldInfo nextVoiceField;
        private Harmony harmony;
        private Harmony localCapture;
        private static MethodInfo voiceTick;
        private static MethodInfo voiceStop;
        private sealed class RevivalAttempt { public bool Tried; }
        private static readonly ConditionalWeakTable<object, RevivalAttempt> revivalAttempts = new ConditionalWeakTable<object, RevivalAttempt>();

        private void Awake()
        {
            addNaturalMasked = Config.Bind("Spawns", "AllowMaskedOnAllHostileMoons", true, "Add a small Masked spawn weight to moons that spawn indoor enemies. Applied on every peer to keep enemy indices aligned.");
            maskedWeight = Config.Bind("Spawns", "MinimumMaskedWeight", 14, new ConfigDescription("Minimum relative spawn weight, NOT a percentage. Other enemies keep their weights.", new AcceptableValueRange<int>(1, 100)));
            naturalLimit = Config.Bind("Spawns", "NaturalMaskedLimit", 3, new ConfigDescription("Vanilla natural-spawn cap. Does not cap death-conversion spawns.", new AcceptableValueRange<int>(1, 6)));
            ConfigEntry<int> carryChance = Config.Bind("Loot", "CarryChancePercent", 60, new ConfigDescription("Chance that a mimic appears already holding vanilla scrap. Dropped scrap is worth at most 12.", new AcceptableValueRange<int>(0, 100)));
            CarryChancePercent = carryChance.Value;
            ConfigEntry<bool> forceLoot = Config.Bind("Debug", "ForceMimicLoot", false, "Test only. Every suitable mimic carries loot. Does not bypass a missing hand or item.");
            if (forceLoot.Value) CarryChancePercent = 100;
            Type behaviour = AccessTools.TypeByName("SkinwalkersCompat.SkinwalkerBehaviour");
            if (behaviour == null) throw new MissingMemberException("SkinwalkersCompat behaviour was not found.");
            aiField = AccessTools.Field(behaviour, "ai");
            nextVoiceField = AccessTools.Field(behaviour, "nextTimeToPlayAudio");
            MethodInfo schedule = AccessTools.Method(behaviour, "SetNextTime");
            if (aiField == null || nextVoiceField == null || schedule == null)
                throw new MissingMemberException("SkinwalkersCompat 2.1.5 voice scheduling API was not found.");
            Type bodyCheck = AccessTools.TypeByName("SlayerDeadBodiesBecomeZombiesRandomly.BodyCheck");
            MethodInfo revivalCheck = bodyCheck == null ? null : AccessTools.Method(bodyCheck, "becomeZombieCheck");
            if (revivalCheck == null) throw new MissingMethodException("NightOfTheLivingMimic 1.2.1 revival check is missing.");
            VoiceProfile.Configure(Config, Logger);
            VoiceLibrary.Notice = delegate(string message) { Logger.LogInfo(message); };
            VoiceLibrary.Open(VoiceProfile.LibraryEnabled, VoiceProfile.LibraryPersist, VoiceProfile.LibraryDeleteOnDisable, VoiceProfile.LibraryMaxAge, VoiceLibrary.DefaultDirectory(), VoiceLibrary.ReadLocalPeerFile());
            harmony = new Harmony("cega.company.mimicbalance");
            try
            {
                VoiceProfile.Install(harmony, behaviour);
                harmony.Patch(schedule, postfix: new HarmonyMethod(typeof(MimicBalance), "AdjustVoiceInterval"));
                harmony.Patch(AccessTools.Method(typeof(RoundManager), "GenerateNewFloor"), prefix: new HarmonyMethod(typeof(MimicBalance), "PrepareMaskedSpawns"));
                harmony.Patch(revivalCheck, prefix: new HarmonyMethod(typeof(MimicBalance), "OneRevivalAttempt"));
                Type appearance = typeof(MimicBalance).Assembly.GetType("CEGACompany.CrewAppearance");
                if (appearance == null) throw new MissingMemberException("Crew appearance was not compiled into the mimic balance plugin.");
                appearance.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { harmony });
                Type motion = typeof(MimicBalance).Assembly.GetType("CEGACompany.PlayerMotionPatch");
                if (motion == null) throw new MissingMemberException("Player motion was not compiled into the mimic balance plugin.");
                motion.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { harmony });
                Type carried = typeof(MimicBalance).Assembly.GetType("CEGACompany.CarriedLootPatch");
                if (carried == null) throw new MissingMemberException("Carried loot was not compiled into the mimic balance plugin.");
                carried.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { harmony });
                Type act = typeof(MimicBalance).Assembly.GetType("CEGACompany.PlayerActPatch");
                if (act == null) throw new MissingMemberException("Player act was not compiled into the mimic balance plugin.");
                act.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { harmony });
                Type emote = typeof(MimicBalance).Assembly.GetType("CEGACompany.PlayerEmotePatch");
                if (emote == null) throw new MissingMemberException("Player emotes were not compiled into the mimic balance plugin.");
                emote.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { harmony });
            }
            catch
            {
                harmony.UnpatchSelf();
                throw;
            }
            Type sync = typeof(MimicBalance).Assembly.GetType("CEGACompany.VoiceSync");
            if (sync != null)
            {
                MethodInfo install = sync.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic);
                voiceTick = sync.GetMethod("Tick", BindingFlags.Static | BindingFlags.NonPublic);
                voiceStop = sync.GetMethod("Shutdown", BindingFlags.Static | BindingFlags.NonPublic);
                if (install != null) install.Invoke(null, null);
            }
            localCapture = new Harmony("cega.company.localvoicecapture");
            try { LocalVoiceCapture.Install(localCapture); }
            catch (Exception error)
            {
                localCapture.UnpatchSelf();
                Logger.LogWarning("Could not archive outgoing game voice: " + error.Message);
            }
            Logger.LogInfo("Balanced mimics ready; matching enemy tables are prepared on host and clients.");
        }

        private static bool OneRevivalAttempt(object __instance, ref bool __0)
        {
            RevivalAttempt attempt = revivalAttempts.GetValue(__instance, delegate(object key) { return new RevivalAttempt(); });
            if (attempt.Tried) return false;
            attempt.Tried = true;
            // Apply the configured probability even to the original mod's forced
            // pickup/curse path. A failed roll must not be retried every 45 seconds.
            __0 = false;
            return true;
        }

        private static void AdjustVoiceInterval(object __instance)
        {
            float next = (float)nextVoiceField.GetValue(__instance);
            if (float.IsNaN(next) || float.IsInfinity(next) || next <= Time.time) return;
            EnemyAI enemy = aiField.GetValue(__instance) as EnemyAI;
            if (enemy == null) return;
            float retry = VoiceProfile.TakeRearm(enemy);
            float wait = VoicePolicy.Earlier(VoiceProfile.Delay(enemy), retry);
            nextVoiceField.SetValue(__instance, Time.time + wait);
        }

        private static void PrepareMaskedSpawns(RoundManager __instance)
        {
            if (!addNaturalMasked.Value || __instance == null) return;
            SelectableLevel level = __instance.currentLevel;
            if (level == null || !level.spawnEnemiesAndScrap || level.Enemies == null) return;
            foreach (SpawnableEnemyWithRarity entry in level.Enemies)
            {
                if (entry.enemyType == null || entry.enemyType.enemyName != "Masked") continue;
                entry.rarity = Math.Max(entry.rarity, maskedWeight.Value);
                entry.enemyType.MaxCount = naturalLimit.Value;
                return;
            }
            foreach (EnemyType enemy in Resources.FindObjectsOfTypeAll<EnemyType>())
            {
                if (enemy == null || enemy.enemyName != "Masked") continue;
                enemy.MaxCount = naturalLimit.Value;
                level.Enemies.Add(new SpawnableEnemyWithRarity(enemy, maskedWeight.Value));
                return;
            }
        }

        float nextSpecies;

        private void Update()
        {
            if (Time.unscaledTime >= nextSpecies)
            {
                nextSpecies = Time.unscaledTime + 2f;
                EnemyAI[] found = FindObjectsOfType<EnemyAI>();
                if (found != null)
                {
                    for (int i = 0; i < found.Length; i++)
                    {
                        EnemyAI enemy = found[i];
                        if (enemy == null || enemy.isEnemyDead) continue;
                        VoicePolicy.Speech.NotePresent(enemy.GetType().Name, enemy.GetInstanceID());
                    }
                }
            }
            StartOfRound round = StartOfRound.Instance;
            var comms = round == null ? null : round.voiceChatModule;
            bool accept = VoiceProfile.LibraryEnabled && round != null && round.localPlayerController != null &&
                comms != null && comms.IsNetworkInitialized && !comms.IsMuted;
            VoiceLibrary.DeferDisk = true;
            LocalVoiceCapture.Drain(accept, false, System.Diagnostics.Stopwatch.GetTimestamp());
            if (voiceTick != null) voiceTick.Invoke(null, null);
            VoiceLibrary.Maintain();
        }

        private void OnApplicationQuit()
        {
            LocalVoiceCapture.Drain(false, true, System.Diagnostics.Stopwatch.GetTimestamp());
        }

        private void OnDestroy()
        {
            LocalVoiceCapture.Drain(false, true, System.Diagnostics.Stopwatch.GetTimestamp());
            if (voiceStop != null) voiceStop.Invoke(null, null);
            VoiceLibrary.Close();
            if (localCapture != null) localCapture.UnpatchSelf();
            if (harmony != null) harmony.UnpatchSelf();
        }
    }
}
