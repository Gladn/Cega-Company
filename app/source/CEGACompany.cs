using System;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CEGACompany
{
    [BepInPlugin("cega.company.branding", "CEGA COMPANY", "1.0.5")]
    [BepInDependency("me.swipez.melonloader.morecompany", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class Branding : BaseUnityPlugin
    {
        private static Texture2D logo;
        private static FieldInfo logoField;
        private static FieldInfo cosmeticsRootField;
        private static BepInEx.Logging.ManualLogSource brandingLog;
        private Harmony harmony;

        private void Awake()
        {
            try
            {
                string folder = Path.GetDirectoryName(typeof(Branding).Assembly.Location);
                string path = Path.Combine(folder, "cega-company.png");
                if (!File.Exists(path)) throw new FileNotFoundException("CEGA COMPANY logo is missing", path);
                logo = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(logo, File.ReadAllBytes(path), false))
                    throw new InvalidDataException("Unable to decode CEGA COMPANY PNG");
                logo.name = "CEGA COMPANY";
                logo.hideFlags = HideFlags.HideAndDontSave;
                logo.filterMode = FilterMode.Bilinear;
                Type main = AccessTools.TypeByName("MoreCompany.MainClass");
                Type menu = AccessTools.TypeByName("MoreCompany.MenuManagerLogoOverridePatch");
                if (main == null || menu == null) throw new MissingMemberException("MoreCompany 1.14.0 menu types were not found");
                logoField = AccessTools.Field(main, "mainLogo");
                if (logoField == null || logoField.FieldType != typeof(Texture2D))
                    throw new MissingFieldException("MoreCompany.MainClass.mainLogo is unavailable");
                MethodInfo menuHook = AccessTools.Method(menu, "Awake_Postfix");
                if (menuHook == null) throw new MissingMethodException("MoreCompany menu hook is unavailable");
                harmony = new Harmony("cega.company.branding");
                // Replace the texture before MoreCompany creates its normal menu and
                // loading-screen sprites. Keep all its menu and cosmetic logic intact.
                harmony.Patch(menuHook,
                    prefix: new HarmonyMethod(typeof(Branding), "ApplyLogo"),
                    postfix: new HarmonyMethod(typeof(Branding), "ArrangeMainMenu"));
                brandingLog = Logger;
                Type registry = AccessTools.TypeByName("MoreCompany.Cosmetics.CosmeticRegistry");
                if (registry != null)
                    cosmeticsRootField = AccessTools.Field(registry, "cosmeticGUIGlobalScale");
                ApplyLogo();
                Logger.LogInfo("CEGA COMPANY logo ready; MoreCompany gameplay remains enabled.");
            }
            catch (Exception error)
            {
                if (harmony != null) harmony.UnpatchSelf();
                Logger.LogError("CEGA COMPANY branding could not load: " + error);
            }
        }

        private static void ApplyLogo()
        {
            if (logo != null && logoField != null) logoField.SetValue(null, logo);
        }

        // MoreCompany creates this separate canvas during Awake_Postfix.
        // Move only its main-menu activation button, never the cosmetic catalog.
        private static void AlignCosmeticsButton(MenuManager menu)
        {
            var layout = menu.gameObject.GetComponent<CosmeticsCornerAligned>();
            if (layout == null) layout = menu.gameObject.AddComponent<CosmeticsCornerAligned>();
            layout.Initialize(cosmeticsRootField, brandingLog);
        }

        private static void ArrangeMainMenu(MenuManager __0)
        {
            if (__0.isInitScene || __0.transform.parent == null) return;
            AlignCosmeticsButton(__0);
            if (__0.versionNumberText != null) __0.versionNumberText.enabled = false;

            Transform buttons = __0.transform.parent.Find("MenuContainer/MainButtons");
            if (buttons == null) return;
            var header = buttons.Find("HeaderImage") as RectTransform;
            var host = buttons.Find("HostButton") as RectTransform;
            if (header == null || host == null) return;

            Image image = header.GetComponent<Image>();
            if (image == null || image.sprite == null || image.sprite.texture != logo) return;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var layout = buttons.gameObject.AddComponent<MainMenuLogoLayout>();
            layout.Initialize(header, host, (float)logo.width / logo.height);
        }
    }

    internal sealed class CosmeticsCornerAligned : MonoBehaviour
    {
        private FieldInfo rootField;
        private BepInEx.Logging.ManualLogSource log;
        private Coroutine pending;
        private int width, height;
        private readonly Vector3[] corners = new Vector3[4];

        internal void Initialize(FieldInfo field, BepInEx.Logging.ManualLogSource logger)
        {
            rootField = field;
            log = logger;
            Schedule();
        }

        private void OnRectTransformDimensionsChange() { Schedule(); }
        private void OnEnable() { Schedule(); }
        private void OnDisable()
        {
            if (pending != null) StopCoroutine(pending);
            pending = null;
        }

        private void Schedule()
        {
            if (log != null && isActiveAndEnabled && pending == null)
                pending = StartCoroutine(AlignAfterLayout());
        }

        private System.Collections.IEnumerator AlignAfterLayout()
        {
            // Bounded wait for the separate MoreCompany canvas and initial layout.
            for (int attempt = 0; attempt < 8; attempt++)
            {
                yield return new WaitForEndOfFrame();
                if (TryAlign()) { pending = null; yield break; }
            }
            log.LogWarning("CEGA cosmetics alignment: button unavailable after layout.");
            pending = null;
        }

        private bool TryAlign()
        {
            try
            {
                var root = rootField == null ? null : rootField.GetValue(null) as Transform;
                var button = root == null ? null : root.Find("ActivateButton") as RectTransform;
                if (button == null || button.GetComponent<Button>() == null) return false;
                var canvas = button.GetComponentInParent<Canvas>();
                var parent = button.parent as RectTransform;
                if (canvas == null || parent == null) return false;
                canvas = canvas.rootCanvas;
                Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay && camera == null) return false;
                button.GetWorldCorners(corners);
                Vector2 before = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
                // Bottom-right of the button: 3% inset on both screen axes.
                Vector2 target = new Vector2(Screen.width * 0.97f, Screen.height * 0.03f);
                Vector2 from, to;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, before, camera, out from) ||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, target, camera, out to)) return false;
                button.anchoredPosition += to - from;
                button.GetWorldCorners(corners);
                Vector2 after = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
                width = Screen.width; height = Screen.height;
                log.LogInfo("CEGA cosmetics alignment: before=" + before + ", after=" + after +
                    ", target=" + target + ", screen=" + width + "x" + height);
                return (after - target).sqrMagnitude <= 4f;
            }
            catch (Exception error)
            {
                log.LogWarning("CEGA cosmetics alignment failed: " + error);
                return false;
            }
        }
    }

    internal sealed class MainMenuLogoLayout : MonoBehaviour
    {
        private RectTransform menu;
        private RectTransform header;
        private RectTransform host;
        private float aspect;
        private readonly Vector3[] hostCorners = new Vector3[4];

        internal void Initialize(RectTransform logo, RectTransform hostButton, float logoAspect)
        {
            menu = (RectTransform)transform;
            header = logo;
            host = hostButton;
            aspect = logoAspect;
            ResizeLogo();
        }

        private void OnEnable() { ResizeLogo(); }
        private void OnRectTransformDimensionsChange() { ResizeLogo(); }

        private void ResizeLogo()
        {
            if (header == null || host == null) return;
            const float topPadding = 12f;
            const float buttonGap = 12f;
            host.GetWorldCorners(hostCorners);
            float hostTop = menu.InverseTransformPoint(hostCorners[1]).y;
            float availableHeight = Mathf.Max(0f, menu.rect.yMax - hostTop - topPadding - buttonGap);
            float width = Mathf.Min(menu.rect.width * 0.68f, availableHeight * aspect);
            header.anchorMin = header.anchorMax = header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -topPadding);
            header.localScale = Vector3.one;
            header.sizeDelta = new Vector2(width, width / aspect);
        }
    }
}
