using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycamspectator", "CEGA Spectator BodyCam", "1.2.0")]
    [BepInDependency("Zaggy1024.OpenBodyCams", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class SpectatorBodyCam : BaseUnityPlugin
    {
        private sealed class FeedState
        {
            internal bool Owned;
            internal bool Prior;
            internal float NextLog;
            public FeedState() {}
        }
        private static readonly ConditionalWeakTable<object, FeedState> States =
            new ConditionalWeakTable<object, FeedState>();
        private static SpectatorBodyCam instance;
        private static Harmony patcher;
        private static FieldInfo main;
        private static PropertyInfo force, invalid, target;
        private static MethodInfo powered;
        private static FieldInfo cameraField;
        private static PropertyInfo cameraProperty, blanked, status;
        private static MethodInfo setTarget;
        private static BepInEx.Configuration.ConfigEntry<bool> fallback;
        private void Awake()
        {
            instance = this;
            fallback = Config.Bind("Recovery", "UseSpectatorFallback", true, "Use spectator view when the selected feed is the dead local player or missing.");
            Type body = AccessTools.TypeByName("OpenBodyCams.BodyCamComponent");
            Type ship = AccessTools.TypeByName("OpenBodyCams.ShipObjects");
            if (body == null || ship == null) return;
            main = AccessTools.Field(ship, "MainBodyCam");
            force = AccessTools.Property(body, "ForceEnableCamera");
            invalid = AccessTools.Property(body, "ForceTargetInvalid");
            target = AccessTools.Property(body, "CurrentTarget");
            powered = AccessTools.Method(body, "IsScreenPowered", Type.EmptyTypes);
            cameraField = AccessTools.Field(body, "Camera");
            cameraProperty = AccessTools.Property(body, "Camera");
            blanked = AccessTools.Property(body, "IsBlanked");
            status = AccessTools.Property(body, "CameraStatus");
            setTarget = AccessTools.Method(body, "SetTargetToTransform", new Type[] { typeof(Transform) });
            MethodInfo late = AccessTools.Method(body, "LateUpdate", Type.EmptyTypes);
            if (main == null || force == null || invalid == null || target == null || powered == null || late == null)
            {
                Logger.LogError("BodyCam observer API unavailable; stock behavior preserved.");
                return;
            }
            var h = new Harmony("cega.company.bodycamspectator");
            try
            {
                h.Patch(late, prefix: new HarmonyMethod(typeof(SpectatorBodyCam), "BeforeRender"),
                    postfix: new HarmonyMethod(typeof(SpectatorBodyCam), "AfterRender"));
                patcher = h;
                Logger.LogInfo("CEGA BodyCam 1.2: observer recovery and camera diagnostics active.");
            }
            catch (Exception ex) { h.UnpatchSelf(); Logger.LogError(ex.ToString()); }
        }
        private void OnDestroy()
        {
            if (patcher != null) patcher.UnpatchSelf();
            patcher = null;
            instance = null;
        }
        private static void BeforeRender(object __instance)
        {
            if (instance == null || !ReferenceEquals(main.GetValue(null), __instance)) return;
            var state = States.GetOrCreateValue(__instance);
            try
            {
                var round = StartOfRound.Instance;
                // Observer death is independent of the selected stock feed.
                if (fallback.Value && setTarget != null && round != null && round.localPlayerController != null &&
                    round.localPlayerController.isPlayerDead && round.spectateCamera != null &&
                    round.spectateCamera.isActiveAndEnabled && (bool)powered.Invoke(__instance, null))
                {
                    var current = target.GetValue(__instance, null) as Transform;
                    // Solo only: do not override a surviving teammate or radar booster in multiplayer.
                    var players = round.allPlayerScripts;
                    bool solo = players != null;
                    if (players != null)
                        foreach (var player in players)
                            if (player != null && player != round.localPlayerController && player.isPlayerControlled)
                                solo = false;
                    if (solo && current != round.spectateCamera.transform)
                        setTarget.Invoke(__instance, new object[] { round.spectateCamera.transform });
                }
                bool allow = round != null && round.localPlayerController != null &&
                    round.localPlayerController.isPlayerDead &&
                    (bool)powered.Invoke(__instance, null) &&
                    target.GetValue(__instance, null) as Transform != null &&
                    !(bool)invalid.GetValue(__instance, null);
                if (allow)
                {
                    if (!state.Owned) { state.Prior = (bool)force.GetValue(__instance, null); state.Owned = true; }
                    if (!(bool)force.GetValue(__instance, null)) force.SetValue(__instance, true, null);
                }
                else if (state.Owned)
                {
                    force.SetValue(__instance, state.Prior, null);
                    state.Owned = false;
                }
            }
            catch (Exception ex) { ReportError(state, ex); }
        }
        private static void AfterRender(object __instance)
        {
            if (instance == null || !ReferenceEquals(main.GetValue(null), __instance)) return;
            var state = States.GetOrCreateValue(__instance);
            var round = StartOfRound.Instance;
            if (round == null || round.localPlayerController == null ||
                !round.localPlayerController.isPlayerDead || Time.unscaledTime < state.NextLog) return;
            state.NextLog = Time.unscaledTime + 2f;
            try
            {
                instance.Logger.LogInfo("CEGA BodyCam observer: dead=true powered=" +
                    powered.Invoke(__instance, null) + " force=" + force.GetValue(__instance, null) +
                    " invalid=" + invalid.GetValue(__instance, null) +
                    " targetPresent=" + (target.GetValue(__instance, null) as Transform != null) +
                    " owned=" + state.Owned + " " + DescribeCamera(__instance));
            }
            catch (Exception ex) { ReportError(state, ex); }
        }
        private static string DescribeCamera(object receiver)
        {
            var cam = (cameraProperty != null ? cameraProperty.GetValue(receiver, null) :
                cameraField != null ? cameraField.GetValue(receiver) : null) as Camera;
            if (cam == null) return "cameraMissing=true";
            var texture = cam.targetTexture;
            return "cameraEnabled=" + cam.enabled + " cameraActive=" + cam.isActiveAndEnabled +
                " mask=" + cam.cullingMask + " texturePresent=" + (texture != null) +
                " textureCreated=" + (texture != null && texture.IsCreated()) +
                " blanked=" + (blanked == null ? "unknown" : Convert.ToString(blanked.GetValue(receiver, null))) +
                " status=" + (status == null ? "unknown" : Convert.ToString(status.GetValue(receiver, null)));
        }
        private static void ReportError(FeedState state, Exception ex)
        {
            if (Time.unscaledTime < state.NextLog) return;
            state.NextLog = Time.unscaledTime + 10f;
            instance.Logger.LogWarning(ex.ToString());
        }
    }
}
