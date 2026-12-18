using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace CEGACompany
{
    internal static class AutoOnlineStartup
    {
        private enum SelectionState { Waiting, Selecting, Returned, Failed }
        private static MethodInfo choose;
        private static ManualLogSource log;
        private static object scene;
        private static SelectionState state;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            Type type = PatchTarget.RequireType("PreInitSceneScript");
            choose = AccessTools.Method(type, "ChooseLaunchOption", new[] { typeof(bool) });
            MethodInfo flagged = AccessTools.Method(type, "SetLaunchPanelsEnabled", new[] { typeof(bool) });
            MethodInfo parameterless = AccessTools.Method(type, "SetLaunchPanelsEnabled", Type.EmptyTypes);
            if (!IsInstanceVoid(choose) || (!IsInstanceVoid(flagged) && !IsInstanceVoid(parameterless)))
                throw new MissingMethodException("Unsupported PreInitSceneScript launch API.");

            log = logger;
            scene = null;
            state = SelectionState.Waiting;
            PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), choose, prefix: "ObserveChoice");
            // Both overloads may exist; do not assume the bool overload is the entry point.
            if (IsInstanceVoid(flagged))
                PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), flagged, postfix: "AfterPanelsWithFlag");
            if (IsInstanceVoid(parameterless))
                PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), parameterless, postfix: "AfterPanels");
            log.LogInfo("Startup.AutoSelectOnline: installed; bool=" + IsInstanceVoid(flagged) +
                ", parameterless=" + IsInstanceVoid(parameterless));
        }

        private static bool IsInstanceVoid(MethodInfo method)
        {
            return method != null && !method.IsStatic && method.ReturnType == typeof(void);
        }

        private static void TrackScene(object instance)
        {
            if (ReferenceEquals(scene, instance)) return;
            scene = instance;
            state = SelectionState.Waiting;
        }

        private static void ObserveChoice(object __instance)
        {
            if (__instance == null) return;
            TrackScene(__instance);
            // Respect a manual or third-party choice and prevent recursive selection.
            if (state == SelectionState.Waiting)
                state = SelectionState.Selecting;
        }

        private static void AfterPanelsWithFlag(object __instance, bool __0)
        {
            if (__0) AfterPanels(__instance);
        }

        private static void AfterPanels(object __instance)
        {
            if (__instance == null || choose == null) return;
            TrackScene(__instance);
            if (state != SelectionState.Waiting) return;
            state = SelectionState.Selecting;
            try
            {
                log.LogInfo("Startup.AutoSelectOnline: requesting Online mode.");
                choose.Invoke(__instance, new object[] { true });
                state = SelectionState.Returned;
                log.LogInfo("Startup.AutoSelectOnline: launch option returned; scene transition not yet verified.");
            }
            catch (Exception error)
            {
                state = SelectionState.Failed;
                // The original method may have partially initialized networking.
                // Never retry blindly or suppress the manual menu.
                log.LogWarning("Startup.AutoSelectOnline: automatic selection failed; use the game menu if available. " + error);
            }
        }

        internal static void Shutdown()
        {
            choose = null;
            log = null;
            scene = null;
            state = SelectionState.Waiting;
        }
    }
}
