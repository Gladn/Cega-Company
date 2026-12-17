using System;
using BepInEx;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using System.Reflection;
using System.Globalization;

namespace CEGACompany
{
    public static class FearPlayerPolicy
    {
        public static bool ShouldApply(bool local, bool controlled, bool dead)
        {
            return local && controlled && !dead;
        }
    }

    [BepInPlugin("cega.company.fearcompatibility", "CEGA Fear Compatibility", "1.0.1")]
    [BepInDependency("thej01.lc.FearOverhauled", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class FearCompatibility : BaseUnityPlugin
    {
        private Harmony harmony;
        private static FearCompatibility instance;
        private static float nextSample;
        private static bool sampled;
        private static readonly FieldInfo fearField = AccessTools.Field(typeof(StartOfRound), "fearLevel");
        private static readonly string[] observedNames = { "movementSpeed", "sprintMeter", "sprintTime", "sprintMultiplier", "climbSpeed", "isMovementHindered", "criticallyInjured", "isSprinting", "isJumping" };
        private static readonly FieldInfo[] observed = Array.ConvertAll(observedNames, name => AccessTools.Field(typeof(PlayerControllerB), name));
        private static string Snapshot(PlayerControllerB player)
        {
            string result = "";
            for (int i = 0; i < observed.Length; i++)
            {
                object value = observed[i] == null ? null : observed[i].GetValue(player);
                result += " " + observedNames[i] + "=" + (value == null ? "unknown" : Convert.ToString(value, CultureInfo.InvariantCulture));
            }
            return result;
        }
        private static void BeforeFear(PlayerControllerB __0, out string __state)
        {
            __state = null;
            if (instance == null || !AllowFearUpdate(__0) || Time.realtimeSinceStartup < nextSample) return;
            nextSample = Time.realtimeSinceStartup + 5f;
            try { __state = Snapshot(__0); }
            catch (Exception) { __state = null; }
        }
        private static void AfterFear(PlayerControllerB __0, string __state)
        {
            if (instance == null || __state == null || !AllowFearUpdate(__0)) return;
            try
            {
                object raw = fearField == null ? null : fearField.GetValue(__0.playersManager);
                string fear = raw == null ? "unknown" : Convert.ToString(raw, CultureInfo.InvariantCulture);
                instance.Logger.LogInfo("Fear.EffectsSample fear=" + fear + " before={" + __state + "} after={" + Snapshot(__0) + "}");
            }
            catch (Exception) { if (!sampled) instance.Logger.LogWarning("Fear effect sampling unavailable."); }
            sampled = true;
        }

        private void Awake()
        {
            var target = AccessTools.Method(AccessTools.TypeByName("FearOverhauled.Patches.PlayerControllerBPatch"), "PostUpdate", new[] { typeof(PlayerControllerB) });
            if (target == null || !target.IsStatic || target.ReturnType != typeof(void))
                throw new MissingMethodException("Unsupported FearOverhauled PostUpdate.");
            Harmony created = new Harmony("cega.company.fearcompatibility");
            try
            {
                created.Patch(target, prefix: new HarmonyMethod(typeof(FearCompatibility), "AllowFearUpdate"));
                created.Patch(target, prefix: new HarmonyMethod(typeof(FearCompatibility), "BeforeFear"), postfix: new HarmonyMethod(typeof(FearCompatibility), "AfterFear"));
            }
            catch (Exception ex)
            {
                created.UnpatchSelf();
                Logger.LogError("Fear guard was not installed: " + ex.Message);
                return;
            }
            harmony = created;
            instance = this;
            nextSample = 0f;
            sampled = false;
            Logger.LogInfo("Fear effects restricted to the living, controlled local player.");
        }

        private void OnDestroy()
        {
            if (harmony == null) return;
            harmony.UnpatchSelf();
            harmony = null;
            instance = null;
        }

        // This patches Fear's static postfix, not PlayerControllerB.Update itself.
        // __0 is the player argument of that postfix; other mods still run normally.
        private static bool AllowFearUpdate(PlayerControllerB __0)
        {
            if (__0 == null || __0.playersManager == null) return false;
            return FearPlayerPolicy.ShouldApply(__0 == __0.playersManager.localPlayerController,
                __0.isPlayerControlled, __0.isPlayerDead);
        }
    }
}
