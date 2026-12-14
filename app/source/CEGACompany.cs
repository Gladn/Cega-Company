using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CEGACompany
{
    [BepInPlugin("cega.company.branding", "CEGA COMPANY", "1.0.2")]
    [BepInDependency("me.swipez.melonloader.morecompany", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class Branding : BaseUnityPlugin
    {
        private static Texture2D logo;
        private static FieldInfo logoField;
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

        private static void ArrangeMainMenu(MenuManager __0)
        {
            if (__0.isInitScene || __0.transform.parent == null) return;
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

    internal sealed class MainMenuLogoLayout : MonoBehaviour
    {
        private const float ButtonScale = 0.82f;
        private const float ExtraDrop = 0.075f;
        private RectTransform menu;
        private RectTransform header;
        private RectTransform host;
        private float aspect;
        private bool logoSized;
        private bool cosmeticPlaced;
        private readonly Vector3[] corners = new Vector3[4];
        private readonly Dictionary<int, Vector2> buttonOrigins = new Dictionary<int, Vector2>();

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

        private void LateUpdate()
        {
            if (!logoSized) ResizeLogo();
            PlaceButtons();
            PlaceCosmeticButton();
        }

        private void ResizeLogo()
        {
            if (logoSized || header == null || host == null || menu.rect.height < 100f) return;
            const float topPadding = 12f;
            const float buttonGap = 28f;
            host.GetWorldCorners(corners);
            float hostTop = menu.InverseTransformPoint(corners[1]).y;
            float availableHeight = Mathf.Max(0f, menu.rect.yMax - hostTop - topPadding - buttonGap);
            float width = Mathf.Min(menu.rect.width * 0.68f, availableHeight * aspect);
            if (width < 8f) return;
            header.anchorMin = header.anchorMax = header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -topPadding);
            header.localScale = Vector3.one;
            header.sizeDelta = new Vector2(width, width / aspect);
            logoSized = true;
        }

        private void PlaceButtons()
        {
            if (!logoSized) return;
            for (int i = 0; i < menu.childCount; i++)
            {
                RectTransform child = menu.GetChild(i) as RectTransform;
                if (child == null || child == header) continue;
                int id = child.GetInstanceID();
                if (!buttonOrigins.ContainsKey(id)) buttonOrigins[id] = child.anchoredPosition;
            }
            if (!buttonOrigins.ContainsKey(host.GetInstanceID())) return;

            host.anchoredPosition = buttonOrigins[host.GetInstanceID()];
            host.localScale = new Vector3(ButtonScale, ButtonScale, 1f);
            header.GetWorldCorners(corners);
            float logoBottom = menu.InverseTransformPoint(corners[0]).y;
            host.GetWorldCorners(corners);
            float hostTop = menu.InverseTransformPoint(corners[1]).y;
            float shift = Mathf.Max(0f, logoBottom + 20f - hostTop) + menu.rect.height * ExtraDrop;

            for (int i = 0; i < menu.childCount; i++)
            {
                RectTransform child = menu.GetChild(i) as RectTransform;
                if (child == null || child == header) continue;
                Vector2 origin;
                if (!buttonOrigins.TryGetValue(child.GetInstanceID(), out origin)) continue;
                child.localScale = new Vector3(ButtonScale, ButtonScale, 1f);
                child.anchoredPosition = new Vector2(origin.x, origin.y - shift);
            }
        }

        private void PlaceCosmeticButton()
        {
            if (cosmeticPlaced) return;
            Type registry = AccessTools.TypeByName("MoreCompany.Cosmetics.CosmeticRegistry");
            if (registry == null) return;
            FieldInfo field = AccessTools.Field(registry, "cosmeticGUIGlobalScale");
            if (field == null) return;
            Transform root = field.GetValue(null) as Transform;
            if (root == null) return;
            Transform button = root.Find("ActivateButton");
            if (button == null) return;
            RectTransform rect = button as RectTransform;
            if (rect == null) return;

            Canvas canvas = rect.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
            rect.GetWorldCorners(corners);
            Vector2 bottomRight = RectTransformUtility.WorldToScreenPoint(cam, corners[3]);
            Vector2 pivot = RectTransformUtility.WorldToScreenPoint(cam, rect.position);
            float targetX = Screen.width * 0.954f;
            float targetY = Screen.height * 0.028f;
            Vector2 shifted = pivot + new Vector2(targetX - bottomRight.x, targetY - bottomRight.y);
            RectTransform parent = rect.parent as RectTransform;
            if (parent == null) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, shifted, cam, out local)) return;
            rect.localPosition = new Vector3(local.x, local.y, rect.localPosition.z);
            cosmeticPlaced = true;
        }
    }
}
