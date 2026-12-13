using System;
using BepInEx;
using GameNetcodeStuff;
using HarmonyLib;

namespace CEGACompany
{
    public static class FearPlayerPolicy
    {
        public static bool ShouldApply(bool local, bool controlled, bool dead)
        {
            return local && controlled && !dead;
        }
    }

    [BepInPlugin("cega.company.fearcompatibility", "CEGA Fear Compatibility", "1.0.0")]
    [BepInDependency("thej01.lc.FearOverhauled", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class FearCompatibility : BaseUnityPlugin
    {
        private void Awake()
        {
            var target = AccessTools.Method(AccessTools.TypeByName("FearOverhauled.Patches.PlayerControllerBPatch"), "PostUpdate", new[] { typeof(PlayerControllerB) });
            if (target == null || !target.IsStatic || target.ReturnType != typeof(void))
                throw new MissingMethodException("Unsupported FearOverhauled PostUpdate.");
            new Harmony("cega.company.fearcompatibility").Patch(target,
                prefix: new HarmonyMethod(typeof(FearCompatibility), "AllowFearUpdate"));
            Logger.LogInfo("Fear effects restricted to the living, controlled local player.");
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
