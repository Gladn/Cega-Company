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

    [BepInPlugin("cega.company.ghostcompatibility", "CEGA Ghost Compatibility", "1.0.1")]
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
            FieldInfo vanilla = AccessTools.Field(state, "vanillaMode");
            FieldInfo camera = AccessTools.Field(state, "camControllerActive");
            if (vanilla == null || camera == null || vanilla.FieldType != typeof(bool) || camera.FieldType != typeof(bool))
                throw new InvalidOperationException("Unsupported Poltergeist mode state.");
            MethodInfo[] targets = ResolveSpectatorTargets();
            Harmony created = new Harmony("cega.company.ghostcompatibility");
            try
            {
                for (int i = 0; i < targets.Length; i++)
                    created.Patch(targets[i], prefix: new HarmonyMethod(typeof(GhostCompatibility), "AllowInput"));
            }
            catch (Exception ex)
            {
                created.UnpatchSelf();
                Logger.LogError("Ghost spectator guards were not installed: " + ex.Message);
                return;
            }
            vanillaMode = vanilla;
            cameraActive = camera;
            harmony = created;
            Logger.LogInfo("Protected " + targets.Length + " spectator handlers while the Poltergeist ghost camera is active.");
        }

        private void OnDestroy()
        {
            if (harmony == null) return;
            harmony.UnpatchSelf();
            harmony = null;
        }

        private static MethodInfo[] ResolveSpectatorTargets()
        {
            string[] names = {
                "FPSSpectate.Patches.FPSSpectatePatch:LateUpdate",
                "SpectateEnemy.SpectateEnemies:LateUpdate",
                "SpectateEnemy.SpectateEnemies:ToggleSpectatingMode",
                "SpectateEnemy.SpectateEnemies:SpectateNextEnemy",
                "SpectateEnemy.SpectateEnemies:OnMenuKeyPressed",
                "SpectateEnemy.SpectateEnemies:OnFlashlightKeyPressed",
                "SpectateEnemy.SpectateEnemies:OnZoomOutPressed",
                "SpectateEnemy.SpectateEnemies:OnZoomInPressed"
            };
            MethodInfo[] targets = new MethodInfo[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int split = names[i].LastIndexOf(':');
                string typeName = names[i].Substring(0, split);
                string methodName = names[i].Substring(split + 1);
                MethodInfo method = AccessTools.Method(AccessTools.TypeByName(typeName), methodName);
                if (method == null) throw new MissingMethodException(typeName, methodName);
                targets[i] = method;
            }
            return targets;
        }

        private static bool AllowInput()
        {
            return GhostModePolicy.AllowSpectatorControls((bool)vanillaMode.GetValue(null), (bool)cameraActive.GetValue(null));
        }
    }
}
