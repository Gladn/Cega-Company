using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    internal static class GameplayFixes
    {
        private static ManualLogSource log;
        private static MonoBehaviour coroutineHost;
        private static FieldInfo rpcStage, fuelTime, fuelCurrentEffect, fuelStartingEffect, fuelDefusal, fuelSound, fuelFire, fuelWild, fuelActive;
        private static FieldInfo extractionProp, extractionClips, extractionAudio;
        private static Type emoteType;
        private static readonly HashSet<string> warnings = new HashSet<string>();
        private static readonly Dictionary<int, UnlockableSuit> queuedSuits = new Dictionary<int, UnlockableSuit>();

        internal static void Install(Harmony harmony, ManualLogSource logger, MonoBehaviour host)
        {
            log = logger;
            coroutineHost = host;
            rpcStage = AccessTools.Field(typeof(NetworkBehaviour), "__rpc_exec_stage");
            if (rpcStage == null || !rpcStage.FieldType.IsEnum || Convert.ToInt32(Enum.Parse(rpcStage.FieldType, "Execute")) != 1)
                throw new MissingFieldException("Unsupported Netcode RPC execution stage.");
            Type fuel = RequireType("UsualScrap.Behaviors.FuelCylinderScript");
            fuelTime = RequireField(fuel, "currentTime"); fuelCurrentEffect = RequireField(fuel, "currentEffectTime");
            fuelStartingEffect = RequireField(fuel, "startingEffectTime"); fuelDefusal = RequireField(fuel, "defusalActive");
            fuelSound = RequireField(fuel, "FireSound"); fuelFire = RequireField(fuel, "FireEffect");
            fuelWild = RequireField(fuel, "WildFireEffect"); fuelActive = RequireField(fuel, "activated");
            Patch(harmony, RequireMethod(fuel, "Pitch"), "LocalFuelPitch");
            Patch(harmony, RequireMethod(fuel, "DropAndShipUpdate"), null, null, "GuardDefusalWrite");
            Patch(harmony, RequireMethod(fuel, "ToggleStateServerRpc"), "BeforeFuelState", "AfterFuelState");
            Patch(harmony, RequireMethod(typeof(EnemyVent), "SyncVentSpawnTimeClientRpc"), "ValidVentMessage");
            Patch(harmony, RequireMethod(typeof(MeteorShowers), "Update"), "PrepareMeteorFrame");
            Patch(harmony, RequireMethod(typeof(MeteorShowers), "MeteorUpdate"), "ValidMeteor");
            Patch(harmony, RequireMethod(typeof(HUDManager), "CanPlayerScan"), "CanScanSafely");
            Patch(harmony, RequireMethod(typeof(UnlockableSuit), "SwitchSuitClientRpc"), "SuitReadyOrDefer");
            Patch(harmony, RequireMethod(typeof(PlayerControllerB), "GrabObjectClientRpc"), null, null, "LocalPickupParenting");
            Patch(harmony, RequireMethod(typeof(StartOfRound), "SwitchCamera"), "ValidCamera", null, "SafeCameraCleanup");
            Type extraction = RequireType("MoreShipUpgrades.UpgradeComponents.Items.Contracts.Extraction.ExtractPlayerScript");
            extractionProp = RequireField(extraction, "prop"); extractionClips = RequireField(extraction, "clipDict");
            extractionAudio = RequireField(extraction, "audio");
            MethodInfo iterator = RequireMethod(extraction, "AudioStream");
            var attribute = (System.Runtime.CompilerServices.IteratorStateMachineAttribute)Attribute.GetCustomAttribute(iterator, typeof(System.Runtime.CompilerServices.IteratorStateMachineAttribute));
            if (attribute == null) throw new MissingMemberException("Extraction AudioStream state machine missing.");
            Patch(harmony, RequireMethod(attribute.StateMachineType, "MoveNext"), null, null, "CorrectExtractionSoundType");
            Patch(harmony, RequireMethod(extraction, "PlayAudioLocal"), "ValidExtractionAudio");
            emoteType = RequireType("TooManyEmotes.Patches.ThirdPersonEmoteController");
            Patch(harmony, RequireMethod(emoteType, "OnStopCustomEmoteLocal"), "CanStopEmote");
            TrapCompatibility.Install(harmony, logger);
            InstallDeathVoiceGuards(harmony);
            Application.logMessageReceived += OnUnityLog;
            log.LogInfo("Gameplay guards ready: server fuel timers, enemy indices, meteor lifetime, pickup parenting, extraction audio and session UI.");
        }

        private static Type RequireType(string name) { Type t = AccessTools.TypeByName(name); if (t == null) throw new TypeLoadException(name); return t; }
        private static FieldInfo RequireField(Type t, string n) { FieldInfo f = AccessTools.Field(t, n); if (f == null) throw new MissingFieldException(t.FullName, n); return f; }
        private static MethodInfo RequireMethod(Type t, string n) { MethodInfo m = AccessTools.Method(t, n); if (m == null) throw new MissingMethodException(t.FullName, n); return m; }
        private static void Patch(Harmony h, MethodInfo m, string prefix = null, string postfix = null, string transpiler = null)
        { h.Patch(m, prefix == null ? null : new HarmonyMethod(typeof(GameplayFixes), prefix), postfix == null ? null : new HarmonyMethod(typeof(GameplayFixes), postfix), transpiler == null ? null : new HarmonyMethod(typeof(GameplayFixes), transpiler)); }
        private static void Warn(string key, string message) { if (warnings.Add(key)) log.LogWarning(message); }
        internal static bool Receiving(NetworkBehaviour owner) { return Convert.ToInt32(rpcStage.GetValue(owner)) == 1; }

        private static FieldInfo deathVoicePlayer;

        private static void InstallDeathVoiceGuards(Harmony harmony)
        {
            Type config = RequireType("MoreScreams.Patches.AudioConfig");
            deathVoicePlayer = RequireField(config, "playerControllerB");
            Patch(harmony, RequireMethod(config, "get_DeadBodyT"), "DeathVoiceBody");
            Patch(harmony, RequireMethod(config, "get_AudioSourceT"), "DeathVoiceSource");
            Patch(harmony, RequireMethod(config, "get_IsAliveOrShuttedUp"), "DeathVoicePlayerPresent");
            Type effects = RequireType("MoreScreams.Patches.UpdatePlayerVoiceEffectsPatch");
            Patch(harmony, RequireMethod(effects, "Prefix"), "DeathVoiceHudReady");
        }

        private static PlayerControllerB DeathVoicePlayer(object config)
        {
            return deathVoicePlayer.GetValue(config) as PlayerControllerB;
        }

        private static bool DeathVoiceBody(object __instance, ref Transform __result)
        {
            var player = DeathVoicePlayer(__instance);
            if (player != null && player.deadBody != null) return true;
            __result = null;
            return false;
        }

        private static bool DeathVoiceSource(object __instance, ref Transform __result)
        {
            var player = DeathVoicePlayer(__instance);
            if (player != null && player.currentVoiceChatAudioSource != null) return true;
            __result = null;
            return false;
        }

        private static bool DeathVoicePlayerPresent(object __instance, ref bool __result)
        {
            if (DeathVoicePlayer(__instance) != null) return true;
            __result = true;
            return false;
        }

        private static bool DeathVoiceHudReady() { return HUDManager.Instance != null && SoundManager.Instance != null; }

        private static bool LocalFuelPitch(NetworkBehaviour __instance, ref IEnumerator __result)
        { __result = FuelPitch(__instance); return false; }

        private static IEnumerator FuelPitch(NetworkBehaviour owner)
        {
            yield return null;
            if (owner == null) yield break;
            var timer = (NetworkVariable<float>)fuelTime.GetValue(owner);
            var current = (NetworkVariable<float>)fuelCurrentEffect.GetValue(owner);
            var start = (NetworkVariable<float>)fuelStartingEffect.GetValue(owner);
            var active = (NetworkVariable<bool>)fuelActive.GetValue(owner);
            AudioSource sound = fuelSound.GetValue(owner) as AudioSource;
            ParticleSystem fire = fuelFire.GetValue(owner) as ParticleSystem;
            ParticleSystem wild = fuelWild.GetValue(owner) as ParticleSystem;
            float deadline = Time.realtimeSinceStartup + 2f;
            while (owner != null && owner.IsSpawned && (!active.Value || timer.Value <= 0f) && Time.realtimeSinceStartup < deadline) yield return null;
            while (owner != null && owner.IsSpawned && active.Value && timer.Value > 0f)
            {
                float remaining = timer.Value;
                // These NetworkVariables remain server-authoritative. Clients
                // derive only local sound/particle parameters from the synced timer.
                if (owner.IsServer && current.Value != remaining) current.Value = remaining;
                float progress = 1f - remaining / (start.Value > 0f ? start.Value : 140f);
                bool final = remaining <= 3f;
                if (sound != null)
                {
                    sound.pitch = final ? Mathf.Lerp(1.3f, 1.6f, progress) + UnityEngine.Random.Range(-0.05f, 0.05f) : Mathf.Lerp(1f, 1.3f, progress);
                    sound.volume = final ? Mathf.Lerp(0.4f, 0.8f, progress) : Mathf.Lerp(0.2f, 0.4f, progress);
                }
                if (fire != null) { if (final) fire.Stop(); else { var main = fire.main; main.simulationSpeed = Mathf.Lerp(2f, 4f, progress); } }
                if (final && wild != null && !wild.isPlaying) wild.Play();
                yield return null;
            }
        }

        private static IEnumerable<CodeInstruction> GuardDefusalWrite(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo setter = AccessTools.PropertySetter(typeof(NetworkVariable<bool>), "Value");
            MethodInfo safe = AccessTools.Method(typeof(GameplayFixes), "WriteServerDefusal");
            int count = 0;
            foreach (CodeInstruction i in instructions) { if (i.Calls(setter)) { i.opcode = OpCodes.Call; i.operand = safe; count++; } yield return i; }
            if (count != 1) throw new InvalidProgramException("Unexpected FuelCylinder defusal writes.");
        }
        private static void WriteServerDefusal(NetworkVariable<bool> variable, bool value)
        { if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer) variable.Value = value; }
        private static void BeforeFuelState(NetworkBehaviour __instance, ref bool __state) { __state = __instance.IsServer && Receiving(__instance); }
        private static void AfterFuelState(NetworkBehaviour __instance, bool __0, bool __state)
        { if (__state && __0) ((NetworkVariable<bool>)fuelDefusal.GetValue(__instance)).Value = false; }

        private static bool ValidVentMessage(EnemyVent __instance, int __1)
        {
            if (__instance == null) return false;
            if (!Receiving(__instance)) return true; // preserve server broadcast
            RoundManager round = RoundManager.Instance;
            var enemies = round == null || round.currentLevel == null ? null : round.currentLevel.Enemies;
            if (enemies != null && __1 >= 0 && __1 < enemies.Count && enemies[__1] != null && enemies[__1].enemyType != null)
            {
                AccessTools.Field(typeof(EnemyVent), "roundManager").SetValue(__instance, round);
                return true;
            }
            Warn("vent:" + __1, "Rejected vent message for enemy index " + __1 + "; local count=" + (enemies == null ? -1 : enemies.Count) + ". Host/client enemy tables differ or level is not ready; no replacement enemy was chosen.");
            return false;
        }

        private static bool PrepareMeteorFrame(MeteorShowers __instance)
        {
            if (!MeteorContextReady()) return false;
            if (__instance.meteors != null) __instance.meteors.RemoveAll(delegate(Meteor m) { return m == null || m.phase == 4; });
            return true;
        }
        private static bool MeteorContextReady()
        { return TimeOfDay.Instance != null && RoundManager.Instance != null && RoundManager.Instance.mapPropsContainer != null && StartOfRound.Instance != null && StartOfRound.Instance.audioListener != null && GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController != null; }
        private static bool ValidMeteor(Meteor __0)
        {
            if (__0 == null || !MeteorContextReady() || __0.phase == 4) return false;
            if (__0.phase > 0 && (__0.meteorObject == null || __0.fireParticle == null || __0.fireParticle2 == null))
            {
                if (__0.distantSprite != null) UnityEngine.Object.Destroy(__0.distantSprite);
                if (__0.meteorObject != null) UnityEngine.Object.Destroy(__0.meteorObject);
                __0.phase = 4;
                Warn("meteor", "Retired a stale meteor whose scene objects were destroyed; active meteors remain enabled.");
                return false;
            }
            return true;
        }

        private static bool CanScanSafely(HUDManager __instance, ref bool __result)
        {
            if (__instance != null && GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController != null) return true;
            __result = false; return false;
        }

        private static IEnumerable<CodeInstruction> CorrectExtractionSoundType(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var list = new List<CodeInstruction>(instructions); int count = 0;
            FieldInfo owner = RequireField(__originalMethod.DeclaringType, "<>4__this");
            for (int n = 0; n < list.Count; n++)
            {
                CodeInstruction i = list[n];
                MethodInfo called = n + 1 < list.Count ? list[n + 1].operand as MethodInfo : null;
                if (i.opcode == OpCodes.Ldstr && (string)i.operand == "lost" && called != null && called.Name == "PlayAudioClientRpc")
                {
                    i.opcode = OpCodes.Ldarg_0; i.operand = null; yield return i;
                    yield return new CodeInstruction(OpCodes.Ldfld, owner);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(GameplayFixes), "ExtractionSoundType")); count++;
                }
                else yield return i;
            }
            if (count != 1) throw new InvalidProgramException("Unexpected extraction audio iterator.");
        }
        private static string ExtractionSoundType(object owner)
        { var prop = extractionProp.GetValue(owner) as GrabbableObject; return prop != null && prop.isHeld ? "held" : (prop != null && prop.isInShipRoom ? "safe" : "lost"); }
        private static bool ValidExtractionAudio(object __instance, int __0, string __1)
        {
            var clips = extractionClips.GetValue(null) as IDictionary;
            AudioClip[] pool = __1 != null && clips != null && clips.Contains(__1) ? clips[__1] as AudioClip[] : null;
            if (pool != null && __0 >= 0 && __0 < pool.Length && pool[__0] != null && extractionAudio.GetValue(__instance) as AudioSource != null && extractionProp.GetValue(__instance) as GrabbableObject != null && RoundManager.Instance != null) return true;
            Warn("extraction:" + __1, "Skipped invalid extraction audio index " + __0 + " for '" + __1 + "'; no substitute clip selected."); return false;
        }

        private static IEnumerable<CodeInstruction> LocalPickupParenting(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo parent = AccessTools.Method(typeof(Transform), "SetParent", new Type[] { typeof(Transform), typeof(bool) });
            int count = 0;
            foreach (CodeInstruction i in instructions) { if (i.Calls(parent)) { i.opcode = OpCodes.Call; i.operand = AccessTools.Method(typeof(GameplayFixes), "SetLocalItemParent"); count++; } yield return i; }
            if (count != 2) throw new InvalidProgramException("Unexpected pickup reparenting sites.");
        }
        private static void SetLocalItemParent(Transform item, Transform parent, bool keepWorld)
        {
            if (item == null) return;
            NetworkObject network = item.GetComponent<NetworkObject>();
            GrabbableObject grab = item.GetComponent<GrabbableObject>();
            bool localInventoryMove = grab != null && network != null && network.IsSpawned && !grab.IsServer && network.AutoObjectParentSync;
            if (!localInventoryMove) { item.SetParent(parent, keepWorld); return; }
            // Only this game's local inventory transform adjustment is excluded
            // from automatic NGO parent sync. No ownership or ServerRpc permission changes.
            network.AutoObjectParentSync = false;
            try { item.SetParent(parent, keepWorld); }
            finally { network.AutoObjectParentSync = true; }
        }

        private static bool SuitReadyOrDefer(UnlockableSuit __instance, int __0)
        {
            if (!Receiving(__instance) || SuitReady(__instance, __0)) return true;
            if (__0 < 0) return false;
            queuedSuits[__0] = __instance;
            (coroutineHost != null ? coroutineHost : __instance).StartCoroutine(WaitForSuit(__instance, __0)); return false;
        }
        private static bool SuitReady(UnlockableSuit suit, int player)
        {
            StartOfRound round = StartOfRound.Instance;
            if (suit == null || round == null || round.allPlayerScripts == null || player < 0 || player >= round.allPlayerScripts.Length || GameNetworkManager.Instance == null || GameNetworkManager.Instance.localPlayerController == null || round.unlockablesList == null || round.unlockablesList.unlockables == null || suit.suitID < 0 || suit.suitID >= round.unlockablesList.unlockables.Count) return false;
            PlayerControllerB target = round.allPlayerScripts[player];
            if (target == null || !suit.IsSpawned) return false;
            if (target == GameNetworkManager.Instance.localPlayerController) return true; // original RPC ignores the local player's echo
            return target.thisPlayerModel != null && target.thisPlayerModelLOD1 != null && target.thisPlayerModelLOD2 != null && target.thisPlayerModelArms != null && target.movementAudio != null && target.headCostumeContainer != null && target.lowerTorsoCostumeContainer != null;
        }
        private static IEnumerator WaitForSuit(UnlockableSuit suit, int player)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            UnlockableSuit latest;
            while (suit != null && suit.IsSpawned && Time.realtimeSinceStartup < deadline && queuedSuits.TryGetValue(player, out latest) && latest == suit)
            {
                if (SuitReady(suit, player))
                {
                    queuedSuits.Remove(player);
                    if (GameNetworkManager.Instance.localPlayerController != StartOfRound.Instance.allPlayerScripts[player])
                        UnlockableSuit.SwitchSuitForPlayer(StartOfRound.Instance.allPlayerScripts[player], suit.suitID, false);
                    yield break;
                }
                yield return null;
            }
            if (queuedSuits.TryGetValue(player, out latest) && latest == suit)
            { queuedSuits.Remove(player); Warn("suit:" + player, "Suit update expired while the target player or suit data was unavailable (slot " + player + ")."); }
        }

        private static bool ValidCamera(Camera __0) { return __0 != null; }
        private static IEnumerable<CodeInstruction> SafeCameraCleanup(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo weather = AccessTools.Method(typeof(StormyWeather), "SwitchCamera");
            MethodInfo enabled = AccessTools.PropertySetter(typeof(Behaviour), "enabled");
            int weatherCalls = 0, enableCalls = 0;
            foreach (CodeInstruction i in instructions)
            {
                if (i.Calls(weather)) { i.opcode = OpCodes.Call; i.operand = AccessTools.Method(typeof(GameplayFixes), "SwitchWeatherCamera"); weatherCalls++; }
                else if (i.Calls(enabled)) { i.opcode = OpCodes.Call; i.operand = AccessTools.Method(typeof(GameplayFixes), "SetCameraEnabled"); enableCalls++; }
                yield return i;
            }
            if (weatherCalls != 1 || enableCalls != 2) throw new InvalidProgramException("Unexpected camera switch implementation.");
        }
        private static void SwitchWeatherCamera(StormyWeather weather, Camera camera) { if (weather != null && camera != null) weather.SwitchCamera(camera); }
        private static void SetCameraEnabled(Behaviour camera, bool value) { if (camera != null) camera.enabled = value; }
        private static bool CanStopEmote()
        {
            var manager = GameNetworkManager.Instance;
            var player = manager == null ? null : manager.localPlayerController;
            if (StartOfRound.Instance != null && player != null && player.thisPlayerModel != null && player.thisPlayerModelArms != null && player.ItemSlots != null && StaticObject("localPlayerCameraContainer") != null && StaticObject("gameplayCamera") != null && StaticObject("emoteCameraPivot") != null) return true;
            RequireField(emoteType, "isPerformingEmote").SetValue(null, false);
            Camera camera = StaticObject("emoteCamera") as Camera;
            if (camera != null) camera.enabled = false;
            return false;
        }
        private static UnityEngine.Object StaticObject(string name)
        {
            FieldInfo field = AccessTools.Field(emoteType, name);
            if (field != null) return field.GetValue(null) as UnityEngine.Object;
            PropertyInfo property = AccessTools.Property(emoteType, name);
            return property == null ? null : property.GetValue(null, null) as UnityEngine.Object;
        }

        private static void OnUnityLog(string condition, string stack, LogType kind)
        {
            if (condition != "Only the owner can invoke a ServerRpc that requires ownership!") return;
            var frames = new StackTrace(2, false).GetFrames();
            if (frames == null) return;
            foreach (var frame in frames)
            {
                MethodBase m = frame.GetMethod();
                if (m != null && (m.Name.IndexOf("ServerRpc", StringComparison.Ordinal) >= 0 || m.Name.StartsWith("__rpc_handler_", StringComparison.Ordinal)))
                { Warn("owner:" + m.DeclaringType.FullName + m.Name, "Ownership check retained. Rejected caller: " + m.DeclaringType.FullName + "." + m.Name); break; }
            }
        }
        internal static void Shutdown() { Application.logMessageReceived -= OnUnityLog; queuedSuits.Clear(); coroutineHost = null; }
    }
}
