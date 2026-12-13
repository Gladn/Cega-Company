using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;

namespace CEGACompany
{
    public static class GhostModePolicy
    {
        public static bool AllowSpectatorControls(bool vanillaMode, bool ghostCameraActive)
        {
            return vanillaMode || !ghostCameraActive;
        }
    }

    [BepInPlugin("cega.company.ghostcompatibility", "CEGA Ghost Compatibility", "1.0.0")]
    [BepInDependency("coderCleric.Poltergeist", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("SpectateEnemy", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("5Bit.FPSSpectate", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class GhostCompatibility : BaseUnityPlugin
    {
        private static FieldInfo vanillaMode;
        private static FieldInfo cameraActive;
        private Harmony harmony;

        private void Awake()
        {
            Type state = AccessTools.TypeByName("Poltergeist.Patches");
            vanillaMode = AccessTools.Field(state, "vanillaMode");
            cameraActive = AccessTools.Field(state, "camControllerActive");
            if (vanillaMode == null || cameraActive == null || vanillaMode.FieldType != typeof(bool) || cameraActive.FieldType != typeof(bool))
                throw new InvalidOperationException("Unsupported Poltergeist mode state.");

            harmony = new Harmony("cega.company.ghostcompatibility");
            int count = 0;
            count += Guard("FPSSpectate.Patches.FPSSpectatePatch", "LateUpdate");
            string[] controls = { "LateUpdate", "ToggleSpectatingMode", "SpectateNextEnemy", "OnMenuKeyPressed", "OnFlashlightKeyPressed", "OnZoomOutPressed", "OnZoomInPressed" };
            foreach (string control in controls) count += Guard("SpectateEnemy.SpectateEnemies", control);
            Logger.LogInfo("Protected " + count + " spectator handlers while the Poltergeist ghost camera is active.");
        }

        private int Guard(string typeName, string methodName)
        {
            MethodInfo method = AccessTools.Method(AccessTools.TypeByName(typeName), methodName);
            if (method == null) throw new MissingMethodException(typeName, methodName);
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(GhostCompatibility), "AllowInput"));
            return 1;
        }

        private static bool AllowInput()
        {
            return GhostModePolicy.AllowSpectatorControls((bool)vanillaMode.GetValue(null), (bool)cameraActive.GetValue(null));
        }
    }
}
