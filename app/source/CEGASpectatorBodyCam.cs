using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycamspectator", "CEGA Spectator BodyCam", "1.1.0")]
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
        private void Awake()
        {
            instance = this;
            Type body = AccessTools.TypeByName("OpenBodyCams.BodyCamComponent");
            Type ship = AccessTools.TypeByName("OpenBodyCams.ShipObjects");
            if (body == null || ship == null) return;
            main = AccessTools.Field(ship, "MainBodyCam");
            force = AccessTools.Property(body, "ForceEnableCamera");
            invalid = AccessTools.Property(body, "ForceTargetInvalid");
            target = AccessTools.Property(body, "CurrentTarget");
            powered = AccessTools.Method(body, "IsScreenPowered", Type.EmptyTypes);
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
                Logger.LogInfo("CEGA BodyCam 1.1: observer render gate active; stock target and power preserved.");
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
                    " owned=" + state.Owned);
            }
            catch (Exception ex) { ReportError(state, ex); }
        }
        private static void ReportError(FeedState state, Exception ex)
        {
            if (Time.unscaledTime < state.NextLog) return;
            state.NextLog = Time.unscaledTime + 10f;
            instance.Logger.LogWarning(ex.ToString());
        }
    }
}
