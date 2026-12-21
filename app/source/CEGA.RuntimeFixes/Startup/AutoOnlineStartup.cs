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
        private enum SelectionState { Waiting, Selecting, Verifying, Completed, Failed, Manual }
        private static MethodInfo choose;
        private static ManualLogSource log;
        private static object scene;
        private static SelectionState state;
        private static CanvasGroup hiddenPanel;
        private static readonly System.Collections.Generic.Dictionary<Graphic, bool> hiddenTitles = new System.Collections.Generic.Dictionary<Graphic, bool>();
        private static float originalAlpha;
        private static bool addedGroup;
        private static int hiddenAtFrame;
        private static bool hideUnavailableLogged;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            Type type = PatchTarget.RequireType("PreInitSceneScript");
            choose = AccessTools.Method(type, "ChooseLaunchOption", new[] { typeof(bool) });
            MethodInfo flagged = type.GetMethod("SetLaunchPanelsEnabled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null);
            MethodInfo parameterless = type.GetMethod("SetLaunchPanelsEnabled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            MethodInfo start = AccessTools.Method(type, "Start", Type.EmptyTypes);
            MethodInfo awake = AccessTools.Method(type, "Awake", Type.EmptyTypes);
            if (!IsInstanceVoid(start) && !IsInstanceVoid(awake))
                throw new MissingMethodException("PreInitSceneScript lifecycle hook unavailable.");

            log = logger;
            Canvas.willRenderCanvases -= BeforeRender;
            Canvas.willRenderCanvases += BeforeRender;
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
            // Cover the intro as early as this plugin can render; keep stock initialization intact.
            StartupSplashController.Show(log);

        }

        private static bool IsInstanceVoid(MethodInfo method)
        {
            return method != null && !method.IsStatic && method.ReturnType == typeof(void);
        }

        private static void TrackScene(object instance)
        {
            if (ReferenceEquals(scene, instance)) return;
            RestorePanel();
            hideUnavailableLogged = false;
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
            {
                state = SelectionState.Manual;
                StartupSplashController.Close("manual");
                RestorePanel();
                log.LogInfo("Startup.AutoSelectOnline: external choice observed; automation cancelled.");
            }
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
            StartupSplashController.Show(log);
            BeforeRender();
            if (pending != null) return;
            runner = owner;
            pending = owner.StartCoroutine(WaitForOnlineButton(owner));
        }

        // Restrict visual suppression to a subtree containing only the two
        // stock launch controls. Never hide the entire scene or disable objects.
        private static void BeforeRender()
        {
            if (state != SelectionState.Waiting && state != SelectionState.Selecting &&
                state != SelectionState.Verifying) return;
            var owner = scene as MonoBehaviour;
            if (owner == null || !owner.isActiveAndEnabled) { RestorePanel(); return; }
            if (hiddenPanel != null) { hiddenPanel.alpha = 0f; HideTitles(owner); return; }
            try
            {
                Button online = FindOnlineButton(owner);
                if (online == null) return;
                Button other = null;
                foreach (var root in owner.gameObject.scene.GetRootGameObjects())
                foreach (Button button in root.GetComponentsInChildren<Button>(true))
                {
                    if (button == null || button == online || !button.gameObject.activeInHierarchy) continue;
                    for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    {
                        if (button.onClick.GetPersistentTarget(i) != owner ||
                            button.onClick.GetPersistentMethodName(i) != "ChooseLaunchOption") continue;
                        if (other != null && other != button) return;
                        other = button;
                    }
                }
                if (other == null) return;
                Transform panel = online.transform.parent;
                while (panel != null && !other.transform.IsChildOf(panel)) panel = panel.parent;
                if (panel == null || panel.parent == null) return;
                foreach (Button button in panel.GetComponentsInChildren<Button>(true))
                    if (button != online && button != other) return;
                foreach (CanvasGroup group in panel.GetComponentsInChildren<CanvasGroup>(true))
                    if (group.transform != panel && group.ignoreParentGroups) return;
                hiddenPanel = panel.GetComponent<CanvasGroup>();
                addedGroup = hiddenPanel == null;
                if (addedGroup) hiddenPanel = panel.gameObject.AddComponent<CanvasGroup>();
                originalAlpha = hiddenPanel.alpha;
                hiddenPanel.alpha = 0f;
                HideTitles(owner);
                hiddenAtFrame = Time.frameCount;
                log.LogInfo("Startup.AutoSelectOnline: selector visual suppression applied; frame=" + hiddenAtFrame);
            }
            catch (Exception error)
            {
                RestorePanel();
                if (!hideUnavailableLogged)
                {
                    hideUnavailableLogged = true;
                    log.LogWarning("Startup.AutoSelectOnline: visual suppression unavailable: " + error);
                }
            }
        }

        private static void HideTitles(MonoBehaviour owner)
        {
            // Exact launch-title text only, within the pre-init scene.
            foreach (var root in owner.gameObject.scene.GetRootGameObjects())
            {
                foreach (var label in root.GetComponentsInChildren<Text>(true))
                    HideTitle(label, label.text);
                foreach (var label in root.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
                    HideTitle(label, label.text);
            }
        }

        private static void HideTitle(Graphic label, string value)
        {
            if (label == null || !label.gameObject.activeInHierarchy) return;
            string title = (value ?? string.Empty).Trim().TrimEnd(':', '>', ' ').Trim();
            if (!string.Equals(title, "Режим запуска", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(title, "Launch mode", StringComparison.OrdinalIgnoreCase)) return;
            if (!hiddenTitles.ContainsKey(label))
            {
                hiddenTitles.Add(label, label.canvasRenderer.cull);
                log.LogInfo("Startup.AutoSelectOnline: launch title suppressed; frame=" + Time.frameCount);
            }
            label.canvasRenderer.cull = true;
        }

        private static void RestorePanel()
        {
            foreach (var entry in hiddenTitles)
                if (entry.Key != null) entry.Key.canvasRenderer.cull = entry.Value;
            hiddenTitles.Clear();
            if (hiddenPanel != null)
            {
                hiddenPanel.alpha = originalAlpha;
                if (addedGroup) UnityEngine.Object.Destroy(hiddenPanel);
                if (log != null) log.LogInfo("Startup.AutoSelectOnline: selector visual suppression released; frame=" + Time.frameCount);
            }
            hiddenPanel = null;
            addedGroup = false;
        }

        private static Button TrySelect(MonoBehaviour owner)
        {
            if (state != SelectionState.Waiting || owner == null) return null;
            try
            {
                Button online = FindOnlineButton(owner);
                if (online == null) return null;
                state = SelectionState.Selecting;
                StartupSplashController.Selecting();
                log.LogInfo("Startup.AutoSelectOnline: invoking ChooseLaunchOption(true); frame=" + Time.frameCount);
                // Invoke the known game method with explicit Online=true rather than relying on UnityEvent listeners.
                if (!IsInstanceVoid(choose)) throw new MissingMethodException("ChooseLaunchOption(Boolean)");
                choose.Invoke(owner, new object[] { true });
                state = SelectionState.Verifying;
                StartupSplashController.Selected();
                log.LogInfo("Startup.AutoSelectOnline: handler returned; selectorActive=" +
                    (online != null && online.gameObject.activeInHierarchy) +
                    "; transition=unverified; frame=" + Time.frameCount);
                return online;
            }
            catch (Exception error)
            {
                state = SelectionState.Failed;
                StartupSplashController.Close("fallback");
                RestorePanel();
                log.LogWarning("Startup.AutoSelectOnline: selection failed; no retry: " + error);
                return null;
            }
        }

        private static IEnumerator WaitForOnlineButton(MonoBehaviour owner)
        {
            float deadline = Time.realtimeSinceStartup + 120f;
            // Do not invoke from Awake/Start or a nested panel activation callback.
            yield return null;
            Button candidate = null;
            float stableSince = 0f;
            while (Time.realtimeSinceStartup < deadline && state == SelectionState.Waiting)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                if (owner == null || !ReferenceEquals(scene, owner) || state != SelectionState.Waiting) break;
                Button current = FindOnlineButton(owner);
                if (current == null || current != candidate)
                {
                    candidate = current;
                    stableSince = Time.realtimeSinceStartup;
                    continue;
                }
                // A stable interactable control is a heuristic, not loader readiness.
                if (Time.realtimeSinceStartup - stableSince < 3f) continue;
                Button selected = TrySelect(owner);
                if (state != SelectionState.Verifying) continue;
                float verifyUntil = Time.realtimeSinceStartup + 20f;
                while (Time.realtimeSinceStartup < verifyUntil && state == SelectionState.Verifying)
                {
                    yield return new WaitForSecondsRealtime(0.25f);
                    if (!ReferenceEquals(scene, owner)) yield break;
                    if (selected == null || !selected.gameObject.activeInHierarchy)
                    {
                        state = SelectionState.Completed;
                        RestorePanel();
                        log.LogInfo("Startup.AutoSelectOnline: selector disappeared; main menu not independently verified.");
                        break;
                    }
                }
                if (state == SelectionState.Verifying)
                {
                    state = SelectionState.Failed;
                StartupSplashController.Close("fallback");
                    log.LogWarning("Startup.AutoSelectOnline: transition timeout; manual choice retained; no retry.");
                }
            }
            if (state == SelectionState.Waiting)
            {
                state = SelectionState.Failed;
                StartupSplashController.Close("fallback");
                log.LogWarning("Startup.AutoSelectOnline: readiness timeout; manual choice retained.");
            }
            RestorePanel();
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
            StartupSplashController.Close("shutdown");
            Canvas.willRenderCanvases -= BeforeRender;
            RestorePanel();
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
