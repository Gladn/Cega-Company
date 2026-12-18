using System;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace CEGACompany
{
    internal sealed class StartupSplashController : MonoBehaviour
    {
        private static StartupSplashController instance;
        private ManualLogSource log;
        private Text status;
        private RectTransform indicator;
        private float deadline;
        private RawImage banner;
        private Text fallbackTitle;
        private Text fallbackSubtitle;
        private float nextLogoCheck;
        private bool selected;
        private float nextCheck;
        private bool firstUpdate, firstRender, nativeFinished, nativeProbeFailed;
        private float firstBannerFrame = -1f;
        private bool bannerFrameQueued;
        private readonly System.Diagnostics.Stopwatch startupClock = System.Diagnostics.Stopwatch.StartNew();

        private void TraceStartup(string phase)
        {
            log.LogInfo("Startup.Timing: " + phase + "; elapsedMs=" + startupClock.ElapsedMilliseconds + "; frame=" + Time.frameCount);
        }

        private void ProbeNativeSplash()
        {
            if (nativeFinished || nativeProbeFailed) return;
            try
            {
                if (UnityEngine.Rendering.SplashScreen.isFinished)
                {
                    nativeFinished = true;
                    TraceStartup("native_finished_observed");
                }
            }
            catch (Exception error)
            {
                nativeProbeFailed = true;
                log.LogWarning("Startup.Timing: native probe unavailable: " + error.GetType().Name);
            }
        }

        private System.Collections.IEnumerator ObserveEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            TraceStartup("first_end_of_frame");
        }

        internal static void Show(ManualLogSource logger)
        {
            if (instance != null) return;
            GameObject root = null;
            try
            {
                root = new GameObject("CEGA Startup Splash", typeof(RectTransform), typeof(Canvas));
                DontDestroyOnLoad(root);
                var view = root.AddComponent<StartupSplashController>();
                instance = view;
                view.log = logger;
                view.deadline = Time.realtimeSinceStartup + 145f;
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32767;
                canvas.overrideSorting = true;
                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                var background = view.Rect("Background", root.transform, Vector2.zero, Vector2.one);
                background.gameObject.AddComponent<Image>().color = Color.black;
                view.fallbackTitle = view.Label("CEGA", 112, new Vector2(.1f,.49f), new Vector2(.9f,.68f), new Color(.83f,.13f,.10f));
                view.fallbackSubtitle = view.Label("COMPANY", 52, new Vector2(.1f,.39f), new Vector2(.9f,.50f), new Color(.83f,.13f,.10f));
                view.banner = view.Rect("Original CEGA banner", root.transform, new Vector2(.15f,.34f), new Vector2(.85f,.76f)).gameObject.AddComponent<RawImage>();
                view.banner.raycastTarget = false;
                view.banner.enabled = false;
                // Branding may initialize later; never let its failure abort the overlay.
                view.status = view.Label("Loading game content...", 28, new Vector2(.1f,.17f), new Vector2(.9f,.24f), Color.white);
                var track = view.Rect("Track", root.transform, new Vector2(.25f,.14f), new Vector2(.75f,.145f));
                track.gameObject.AddComponent<Image>().color = new Color(.18f,.18f,.18f);
                view.indicator = view.Rect("Activity", track, Vector2.zero, new Vector2(.2f,1f));
                view.indicator.gameObject.AddComponent<Image>().color = new Color(.83f,.13f,.10f);
                Canvas.willRenderCanvases += view.BeforeRender;
                logger.LogInfo("Startup.Splash: shown; frame=" + Time.frameCount + "; scene=" + SceneManager.GetActiveScene().name);
            }
            catch (Exception error)
            {
                if (root != null) Destroy(root);
                instance = null;
                logger.LogWarning("Startup.Splash: unavailable: " + error.Message);
            }
        }

        private RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Text Label(string value, int size, Vector2 min, Vector2 max, Color color)
        {
            var text = Rect(value, transform, min, max).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size; text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color; text.text = value; text.raycastTarget = false;
            return text;
        }

        internal static void Selecting()
        {
            if (instance == null) return;
            instance.status.text = "Selecting Online mode...";
        }

        internal static void Selected()
        {
            if (instance == null) return;
            instance.selected = true;
            instance.status.text = "Preparing main menu...";
        }

        internal static void Close(string reason)
        {
            if (instance == null) return;
            var view = instance;
            instance = null;
            view.gameObject.SetActive(false);
            view.log.LogInfo("Startup.Splash: closed; reason=" + reason);
            Destroy(view.gameObject);
        }

        private void TryBranding()
        {
            if (banner == null || banner.enabled) return;
            var type = HarmonyLib.AccessTools.TypeByName("CEGACompany.Branding");
            var field = type == null ? null : HarmonyLib.AccessTools.Field(type, "logo");
            var texture = field == null ? null : field.GetValue(null) as Texture2D;
            if (texture == null) return;
            banner.texture = texture;
            // Empirical splash-only tint: preserve red and alpha, attenuate orange cast.
            // The original texture and main-menu material remain untouched.
            banner.color = new Color(1f, 0.08f, 0.35f, 1f);
            // Top anchored banner, sized explicitly without a full-canvas fitter.
            LayoutBanner(texture);
            banner.enabled = true;
            fallbackTitle.enabled = false;
            fallbackSubtitle.enabled = false;
            log.LogInfo("Startup.Splash: original branding texture applied; tint=" + banner.color + "; colorSpace=" + QualitySettings.activeColorSpace);
        }

        private System.Collections.IEnumerator ObserveBannerFrame()
        {
            yield return new WaitForEndOfFrame();
            firstBannerFrame = Time.realtimeSinceStartup;
            TraceStartup("first_branding_end_of_frame");
        }

        private void LayoutBanner(Texture2D texture)
        {
            var parent = (RectTransform)transform;
            var rect = banner.rectTransform;
            float aspect = (float)texture.width / texture.height;
            float width = Mathf.Min(parent.rect.width * .66f, parent.rect.height * .50f * aspect);
            if (width <= 0f) return;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            // Match the observed native logo on the first managed frame, then
            // ease toward the established menu layout without fading.
            float t = firstBannerFrame < 0f ? 0f : Mathf.Clamp01((Time.realtimeSinceStartup - firstBannerFrame - .15f) / .65f);
            t = t * t * (3f - 2f * t);
            float initialWidth = Mathf.Min(parent.rect.width * .436f, parent.rect.height * .775f);
            width = Mathf.Lerp(initialWidth, width, t);
            float initialTop = (parent.rect.height - width / aspect) * .5f;
            rect.anchoredPosition = new Vector2(0f, -Mathf.Lerp(initialTop, parent.rect.height * .038f, t));
            rect.sizeDelta = new Vector2(width, width / aspect);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (banner != null && banner.texture is Texture2D)
                LayoutBanner((Texture2D)banner.texture);
        }

        private void BeforeRender()
        {
            if (!firstRender && log != null) { firstRender = true; TraceStartup("first_canvas_callback"); }
            if (banner != null && banner.texture is Texture2D)
            {
                LayoutBanner((Texture2D)banner.texture);
                if (banner.enabled && !bannerFrameQueued)
                {
                    bannerFrameQueued = true;
                    StartCoroutine(ObserveBannerFrame());
                }
            }
        }

        private void Update()
        {
            if (!firstUpdate)
            {
                firstUpdate = true;
                TraceStartup("first_update");
                StartCoroutine(ObserveEndOfFrame());
            }
            ProbeNativeSplash();
            if (Time.realtimeSinceStartup >= deadline) { Close("timeout"); return; }
            if (!banner.enabled && Time.realtimeSinceStartup >= nextLogoCheck)
            {
                nextLogoCheck = Time.realtimeSinceStartup + .5f;
                try { TryBranding(); } catch (Exception error) { log.LogWarning("Startup.Splash: branding unavailable: " + error.Message); nextLogoCheck = float.PositiveInfinity; }
            }
            float x = Mathf.PingPong(Time.realtimeSinceStartup * .45f, .8f);
            indicator.anchorMin = new Vector2(x,0f);
            indicator.anchorMax = new Vector2(x+.2f,1f);
            if (!selected || Time.realtimeSinceStartup < nextCheck) return;
            nextCheck = Time.realtimeSinceStartup + .25f;
            var scene = SceneManager.GetActiveScene();
            if (!scene.name.Equals("MainMenu", StringComparison.OrdinalIgnoreCase)) return;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var button in root.GetComponentsInChildren<Button>(false))
                if (button.isActiveAndEnabled && button.IsInteractable())
                { Close("main_menu_interactable_candidate"); return; }
        }

        private void OnDestroy()
        {
            Canvas.willRenderCanvases -= BeforeRender;
            if (instance == this) instance = null;
        }
    }
}
