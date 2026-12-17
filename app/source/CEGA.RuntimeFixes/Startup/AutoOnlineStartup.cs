using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace CEGACompany
{
    internal static class AutoOnlineStartup
    {
        private static MethodInfo choose;
        private static ManualLogSource log;
        private static bool requested;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            Type type = PatchTarget.RequireType("PreInitSceneScript");
            choose = AccessTools.Method(type, "ChooseLaunchOption", new[] { typeof(bool) });
            MethodInfo panels = AccessTools.Method(type, "SetLaunchPanelsEnabled", new[] { typeof(bool) });
            bool hasFlag = panels != null;
            if (!hasFlag)
                panels = AccessTools.Method(type, "SetLaunchPanelsEnabled", Type.EmptyTypes);
            if (choose == null || choose.IsStatic || choose.ReturnType != typeof(void) ||
                panels == null || panels.IsStatic || panels.ReturnType != typeof(void))
                throw new MissingMethodException("Unsupported PreInitSceneScript launch API.");

            log = logger;
            requested = false;
            PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), choose, prefix: "ObserveChoice");
            PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), panels,
                postfix: hasFlag ? "AfterPanelsWithFlag" : "AfterPanels");
        }

        private static void ObserveChoice()
        {
            requested = true;
        }

        private static void AfterPanelsWithFlag(object __instance, bool __0)
        {
            if (__0) AfterPanels(__instance);
        }

        private static void AfterPanels(object __instance)
        {
            if (requested || __instance == null) return;
            requested = true;
            try
            {
                log.LogInfo("Startup.AutoSelectOnline: requesting Online mode.");
                choose.Invoke(__instance, new object[] { true });
                log.LogInfo("Startup.AutoSelectOnline: launch option returned.");
            }
            catch (Exception error)
            {
                log.LogWarning("Startup.AutoSelectOnline: automatic selection failed; use the game menu if available. " + error.GetType().Name);
            }
        }

        internal static void Shutdown()
        {
            choose = null;
            log = null;
            requested = false;
        }
    }
}
