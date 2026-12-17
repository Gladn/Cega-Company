using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    // Compatibility bridge: only target selection and spectator-screen power, no rendering internals.
    [BepInPlugin("cega.company.bodycamspectator", "CEGA Spectator BodyCam", "1.0.0")]
    [BepInDependency("Zaggy1024.OpenBodyCams", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class SpectatorBodyCam : BaseUnityPlugin
    {
        private sealed class FeedState
        {
            internal float NextTick;
            internal float NextErrorLog;
            internal bool TargetOverridden;
            internal bool ForceOwned;
            internal bool PriorForce;
            internal bool ScreenWasPowered;
            internal string LastMode;
        }

        private static readonly ConditionalWeakTable<object, FeedState> FeedStates =
            new ConditionalWeakTable<object, FeedState>();

        private static Harmony patcher;
        private static SpectatorBodyCam instance;
        private static FieldInfo mapField;
        private static FieldInfo bodyField;
        private static FieldInfo mainBodyCamField;
        private static PropertyInfo currentTarget;
        private static PropertyInfo forceCamera;
        private static PropertyInfo forceInvalid;
        private static MethodInfo targetTransform;
        private static MethodInfo targetPlayer;
        private static MethodInfo updateTarget;
        private static MethodInfo setPowered;
        private static MethodInfo isPowered;

        private void Awake()
        {
            instance = this;
            Type sync = AccessTools.TypeByName("OpenBodyCams.SyncBodyCamToRadarMap");
            Type body = AccessTools.TypeByName("OpenBodyCams.BodyCamComponent");
            Type ship = AccessTools.TypeByName("OpenBodyCams.ShipObjects");
            if (sync == null || body == null || ship == null)
            {
                Logger.LogError("OpenBodyCams 3.0.13 spectator API not found; no patches installed.");
                return;
            }

            mapField = AccessTools.Field(sync, "MapRenderer");
            bodyField = AccessTools.Field(sync, "BodyCam");
            mainBodyCamField = AccessTools.Field(ship, "MainBodyCam");
            currentTarget = AccessTools.Property(body, "CurrentTarget");
            forceCamera = AccessTools.Property(body, "ForceEnableCamera");
            forceInvalid = AccessTools.Property(body, "ForceTargetInvalid");
            targetTransform = AccessTools.Method(body, "SetTargetToTransform", new[] { typeof(Transform) });
            targetPlayer = AccessTools.Method(body, "SetTargetToPlayer", new[] { typeof(PlayerControllerB) });
            updateTarget = AccessTools.Method(sync, "UpdateBodyCamTarget", Type.EmptyTypes);
            setPowered = AccessTools.Method(body, "SetScreenPowered", new[] { typeof(bool) });
            isPowered = AccessTools.Method(body, "IsScreenPowered", Type.EmptyTypes);
            MethodInfo tick = AccessTools.Method(sync, "Update", Type.EmptyTypes);
            if (mapField == null || bodyField == null || mainBodyCamField == null ||
                currentTarget == null || forceCamera == null || forceInvalid == null ||
                targetTransform == null || targetPlayer == null || updateTarget == null ||
                setPowered == null || isPowered == null || tick == null)
            {
                Logger.LogError("Stock camera API differs from 3.0.13; spectator bridge disabled.");
                return;
            }

            Harmony candidate = new Harmony("cega.company.bodycamspectator");
            try
            {
                candidate.Patch(updateTarget, prefix: new HarmonyMethod(typeof(SpectatorBodyCam), "BeforeTargetUpdate"));
                candidate.Patch(tick, postfix: new HarmonyMethod(typeof(SpectatorBodyCam), "AfterRadarTick"));
                patcher = candidate;
                Logger.LogInfo("Spectator target bridge active; original OpenBodyCams remains the renderer.");
            }
            catch (Exception ex)
            {
                candidate.UnpatchSelf();
                Logger.LogError("Spectator bridge install failed: " + ex.Message);
            }
        }

        private void OnDestroy()
        {
            if (patcher != null) patcher.UnpatchSelf();
            patcher = null;
            instance = null;
        }

        // Intercept the original dead-body branch BEFORE it tries to find corpse head bones.
        // Leave the entire original routing intact for living targets.
        private static bool BeforeTargetUpdate(object __instance)
        {
            if (patcher == null || instance == null || __instance == null) return true;
            var receiver = bodyField.GetValue(__instance) as Behaviour;
            var radar = mapField.GetValue(__instance) as ManualCameraRenderer;
            if (receiver == null || radar == null || !receiver.isActiveAndEnabled) return true;
            if (!ReferenceEquals(mainBodyCamField.GetValue(null), receiver)) return true;

            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.localPlayerController == null) return true;
            bool localDead = round.localPlayerController.isPlayerDead;
            PlayerControllerB selected = radar.targetedPlayer;
            bool selectedDead = selected != null && selected.isPlayerDead;
            if (!selectedDead && !(selected == null && localDead && !RadarBoosterSelected(radar))) return true;

            var living = PickLiving(round.allPlayerScripts, selected);
            var spectator = round.spectateCamera;
            SpectatorFeedChoice choice = SpectatorFeedPolicy.Decide(true, localDead,
                spectator != null && spectator.transform != null, living != null);
            if (choice == SpectatorFeedChoice.Unavailable) return true;

            try
            {
                FeedState state = FeedStates.GetOrCreateValue(__instance);
                Transform desired = choice == SpectatorFeedChoice.Spectator
                    ? spectator.transform : living.transform;
                if (!ReferenceEquals(currentTarget.GetValue(receiver, null), desired))
                {
                    if (choice == SpectatorFeedChoice.Spectator)
                        targetTransform.Invoke(receiver, new object[] { desired });
                    else
                        targetPlayer.Invoke(receiver, new object[] { living });
                }
                state.TargetOverridden = true;
                if (choice == SpectatorFeedChoice.Spectator)
                    forceInvalid.SetValue(receiver, false, null);
                // In the installed game ManualCameraRenderer has no isScreenOn member.
                // Read the original OpenBodyCams receiver state instead.
                if (localDead && !(bool)isPowered.Invoke(receiver, null))
                    setPowered.Invoke(receiver, new object[] { true });
                NoteChange(state, choice == SpectatorFeedChoice.Spectator ? "spectator" : "living",
                    "dead_radar_target");
                return false;
            }
            catch (Exception ex)
            {
                instance.Logger.LogWarning("CEGA outcome: BodyCam.SpectatorBridge stage=failed reason=target_switch type=" +
                    (ex is TargetInvocationException && ex.InnerException != null
                        ? ex.InnerException.GetType().Name : ex.GetType().Name));
                return true; // Fail open: keep the original mod's behavior when compatibility breaks.
            }
        }

        private static void AfterRadarTick(object __instance)
        {
            if (patcher == null || instance == null || __instance == null) return;

            FeedState state = FeedStates.GetOrCreateValue(__instance);
            // Stock sync writes the dead radar target's cave flag every Update.
            // Keep the spectator view valid in that very same frame (no 0.2s flicker).
            if (state.LastMode == "spectator" && forceInvalid != null && bodyField != null)
            {
                var activeCamera = bodyField.GetValue(__instance) as Behaviour;
                if (activeCamera != null && (bool)forceInvalid.GetValue(activeCamera, null))
                    forceInvalid.SetValue(activeCamera, false, null);
            }
            float now = Time.unscaledTime;
            if (now < state.NextTick) return;
            state.NextTick = now + 0.2f; // 5 checks/sec; no per-frame retargeting.

            try
            {
                Tick(__instance, state);
            }
            catch (Exception ex)
            {
                if (now < state.NextErrorLog) return;
                state.NextErrorLog = now + 10f;
                instance.Logger.LogWarning("CEGA outcome: BodyCam.SpectatorBridge stage=failed reason=exception type=" +
                    (ex is TargetInvocationException && ex.InnerException != null
                        ? ex.InnerException.GetType().Name : ex.GetType().Name));
            }
        }

        private static void Tick(object synchronizer, FeedState state)
        {
            var receiver = bodyField.GetValue(synchronizer) as Behaviour;
            var radar = mapField.GetValue(synchronizer) as ManualCameraRenderer;
            if (receiver == null || radar == null || !receiver.isActiveAndEnabled) return;
            if (!ReferenceEquals(mainBodyCamField.GetValue(null), receiver)) return;

            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.localPlayerController == null) return;
            bool localDead = round.localPlayerController.isPlayerDead;

            // Prevent the offscreen ship monitor from stopping its camera during spectating.
            if (localDead)
            {
                if (!state.ForceOwned)
                {
                    state.PriorForce = (bool)forceCamera.GetValue(receiver, null);
                    state.ForceOwned = true;
                }
                if (!(bool)forceCamera.GetValue(receiver, null))
                    forceCamera.SetValue(receiver, true, null);

                // The game's spectator transition may also power off the original radar.
                // Keep the bodycam screen lit after death, even if the radar switched off.
                if (!(bool)isPowered.Invoke(receiver, null))
                    setPowered.Invoke(receiver, new object[] { true });
            }
            else
            {
                state.ScreenWasPowered = (bool)isPowered.Invoke(receiver, null);
                if (state.ForceOwned)
                {
                    forceCamera.SetValue(receiver, state.PriorForce, null);
                    state.ForceOwned = false;
                }
            }

            PlayerControllerB selected = radar.targetedPlayer;
            PlayerControllerB living = PickLiving(round.allPlayerScripts, selected);
            bool selectedDead = selected != null && selected.isPlayerDead;
            // A dead radar target may already have been dropped from targetedPlayer.
            // Preserve explicit radar-booster targets rather than hijacking them.
            if (selected == null && localDead)
                selectedDead = !RadarBoosterSelected(radar);
            Camera spectator = round.spectateCamera;
            SpectatorFeedChoice choice = SpectatorFeedPolicy.Decide(selectedDead, localDead,
                spectator != null && spectator.transform != null, living != null);

            // If no dead player is selected, hand control back to the original mod.
            if (choice == SpectatorFeedChoice.Stock)
            {
                ResetTargetIfNecessary(synchronizer, state);
                return;
            }

            if (choice == SpectatorFeedChoice.Unavailable)
            {
                NoteChange(state, "unavailable", "no_surviving_target_or_spectator");
                return;
            }

            Transform desired = choice == SpectatorFeedChoice.Spectator
                ? spectator.transform : living.transform;
            Transform actual = currentTarget.GetValue(receiver, null) as Transform;
            if (!ReferenceEquals(actual, desired))
            {
                if (choice == SpectatorFeedChoice.Spectator)
                    targetTransform.Invoke(receiver, new object[] { desired });
                else
                    targetPlayer.Invoke(receiver, new object[] { living });
                state.TargetOverridden = true;
                NoteChange(state, choice == SpectatorFeedChoice.Spectator ? "spectator" : "living",
                    "dead_radar_target");
            }

            // The radar's cave flag describes the dead player, not the new camera target.
            if (choice == SpectatorFeedChoice.Spectator &&
                (bool)forceInvalid.GetValue(receiver, null))
                forceInvalid.SetValue(receiver, false, null);
        }

        private static void ResetTargetIfNecessary(object synchronizer, FeedState state)
        {
            if (!state.TargetOverridden) return;
            state.TargetOverridden = false;
            updateTarget.Invoke(synchronizer, null);
            NoteChange(state, "stock", "radar_target_available");
        }

        private static bool RadarBoosterSelected(ManualCameraRenderer radar)
        {
            if (radar.radarTargets == null || radar.targetTransformIndex < 0 ||
                radar.targetTransformIndex >= radar.radarTargets.Count)
                return false;
            Transform target = radar.radarTargets[radar.targetTransformIndex].transform;
            return target != null && target.GetComponent<RadarBoosterItem>() != null;
        }

        private static PlayerControllerB PickLiving(PlayerControllerB[] players, PlayerControllerB selected)
        {
            if (players == null || players.Length == 0) return null;
            int start = 0;
            for (int i = 0; i < players.Length; i++)
                if (ReferenceEquals(players[i], selected)) { start = i + 1; break; }
            for (int offset = 0; offset < players.Length; offset++)
            {
                PlayerControllerB candidate = players[(start + offset) % players.Length];
                if (candidate != null && !candidate.isPlayerDead && candidate.isPlayerControlled)
                    return candidate;
            }
            return null;
        }

        private static void NoteChange(FeedState state, string mode, string reason)
        {
            if (state.LastMode == mode) return;
            state.LastMode = mode;
            if (instance != null)
                instance.Logger.LogInfo("CEGA outcome: BodyCam.SpectatorBridge stage=target_applied mode=" +
                    mode + " reason=" + reason);
        }
    }
}
