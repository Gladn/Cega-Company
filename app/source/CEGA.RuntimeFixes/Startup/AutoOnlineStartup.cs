using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

namespace CEGACompany
{
    internal static class AutoOnlineStartup
    {
        private enum SelectionState { Waiting, Selecting, Returned, Failed, Manual }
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
            MethodInfo start = AccessTools.Method(type, "Start", Type.EmptyTypes);
            MethodInfo awake = AccessTools.Method(type, "Awake", Type.EmptyTypes);
            if (!IsInstanceVoid(start) && !IsInstanceVoid(awake))
                throw new MissingMethodException("PreInitSceneScript lifecycle hook unavailable.");

            log = logger;
            scene = null;
            state = SelectionState.Waiting;
            if (IsInstanceVoid(choose))
                PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), choose, prefix: "ObserveChoice");
            if (IsInstanceVoid(start))
                PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), start, postfix: "AfterLifecycle");
            if (IsInstanceVoid(awake))
                PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), awake, postfix: "AfterLifecycle");
            if (IsInstanceVoid(parameterless))
                PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), parameterless, postfix: "AfterPanels");
            if (IsInstanceVoid(flagged))
                PatchTarget.Apply(harmony, typeof(AutoOnlineStartup), flagged, postfix: "AfterPanelsWithFlag");
            log.LogInfo("Startup.AutoSelectOnline: lifecycle installed; choose=" + choose +
                ", panels=" + flagged + "/" + parameterless);

        }

        private static bool IsInstanceVoid(MethodInfo method)
        {
            return method != null && !method.IsStatic && method.ReturnType == typeof(void);
        }

        private static void TrackScene(object instance)
        {
            if (ReferenceEquals(scene, instance)) return;
            if (runner != null && pending != null) runner.StopCoroutine(pending);
            runner = null;
            pending = null;
            scene = instance;
            state = SelectionState.Waiting;
        }

        private static void ObserveChoice(object __instance)
        {
            if (__instance == null) return;
            TrackScene(__instance);
            // Respect a manual or third-party choice and prevent recursive selection.
            if (state == SelectionState.Waiting)
                state = SelectionState.Manual;
        }

        private static MonoBehaviour runner;
        private static Coroutine pending;

        private static void AfterPanelsWithFlag(object __instance, bool __0)
        {
            if (__0) AfterPanels(__instance);
        }

        private static void AfterPanels(object __instance)
        {
            AfterLifecycle(__instance);
        }

        private static void AfterLifecycle(object __instance)
        {
            var owner = __instance as MonoBehaviour;
            if (owner == null || !owner.isActiveAndEnabled) return;
            TrackScene(owner);
            if (state != SelectionState.Waiting) return;
            TrySelect(owner);
            if (state != SelectionState.Waiting || pending != null) return;
            runner = owner;
            pending = owner.StartCoroutine(WaitForOnlineButton(owner));
        }

        private static void TrySelect(MonoBehaviour owner)
        {
            if (state != SelectionState.Waiting || owner == null) return;
            try
            {
                Button online = FindOnlineButton(owner);
                if (online == null) return;
                state = SelectionState.Selecting;
                log.LogInfo("Startup.AutoSelectOnline: invoking stock Online button; frame=" + Time.frameCount);
                online.onClick.Invoke();
                state = SelectionState.Returned;
                log.LogInfo("Startup.AutoSelectOnline: handler returned; selectorActive=" +
                    (online != null && online.gameObject.activeInHierarchy) +
                    "; transition=unverified; frame=" + Time.frameCount);
            }
            catch (Exception error)
            {
                state = SelectionState.Failed;
                log.LogWarning("Startup.AutoSelectOnline: selection failed; no retry: " + error);
            }
        }

        private static IEnumerator WaitForOnlineButton(MonoBehaviour owner)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                if (owner == null || !ReferenceEquals(scene, owner) || state != SelectionState.Waiting) break;
                TrySelect(owner);
            }
            if (state == SelectionState.Waiting && log != null)
            {
                state = SelectionState.Failed;
                log.LogWarning("Startup.AutoSelectOnline: readiness timeout; no unique eligible Online control; manual menu retained.");
            }
            pending = null;
            runner = null;
        }

        private static Button FindOnlineButton(MonoBehaviour owner)
        {
            Button match = null;
            foreach (var root in owner.gameObject.scene.GetRootGameObjects())
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button == null || button.gameObject.scene != owner.gameObject.scene ||
                    !button.isActiveAndEnabled || !button.IsInteractable()) continue;
                bool bound = false;
                for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    if (button.onClick.GetPersistentTarget(i) == owner &&
                        button.onClick.GetPersistentMethodName(i) == "ChooseLaunchOption") bound = true;
                // Dynamic UnityEvent listeners are not exposed by GetPersistentEventCount.
                // Accept an explicitly named Online control under the pre-init owner as fallback.
                string name = button.name.ToLowerInvariant();
                bool online = name.Contains("online") && !name.Contains("offline");
                foreach (var label in button.GetComponentsInChildren<TMPro.TMP_Text>(true))
                    if ((label.text ?? string.Empty).Trim().StartsWith("Online", StringComparison.OrdinalIgnoreCase) ||
                        (label.text ?? string.Empty).Trim().StartsWith("Онлайн", StringComparison.OrdinalIgnoreCase)) online = true;
                foreach (var label in button.GetComponentsInChildren<Text>(true))
                    if ((label.text ?? string.Empty).Trim().StartsWith("Online", StringComparison.OrdinalIgnoreCase) ||
                        (label.text ?? string.Empty).Trim().StartsWith("Онлайн", StringComparison.OrdinalIgnoreCase)) online = true;
                if (!online) continue;
                if (!bound && !button.transform.IsChildOf(owner.transform)) continue;
                if (match != null) return null;
                match = button;
            }
            return match;
        }

        internal static void Shutdown()
        {
            if (runner != null && pending != null) runner.StopCoroutine(pending);
            runner = null;
            pending = null;
            choose = null;
            log = null;
            scene = null;
            state = SelectionState.Waiting;
        }
    }
}
