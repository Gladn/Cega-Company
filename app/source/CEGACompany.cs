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
    [BepInPlugin("cega.company.branding", "CEGA COMPANY", "1.0.3")]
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
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var layout = buttons.gameObject.AddComponent<MainMenuLogoLayout>();
            layout.Initialize(header, host, (float)logo.width / logo.height);
        }
    }

    internal sealed class MainMenuLogoLayout : MonoBehaviour
    {
        private RectTransform menu;
        private RectTransform header;
        private RectTransform host;
        private float aspect;
        private int cosmeticScreen = -1;
        private readonly Vector3[] corners = new Vector3[4];
        private readonly Dictionary<int, Vector2> buttonOrigins = new Dictionary<int, Vector2>();

        internal void Initialize(RectTransform logo, RectTransform hostButton, float logoAspect)
        {
            menu = (RectTransform)transform;
            header = logo;
            host = hostButton;
            aspect = logoAspect;
            FitMenu();
        }

        private void LateUpdate()
        {
            FitMenu();
            PlaceCosmeticButton();
        }

        private void FitMenu()
        {
            if (header == null || host == null || menu.rect.height < 100f) return;
            Image image = header.GetComponent<Image>();
            if (image != null) image.type = Image.Type.Simple;
            RememberButtons();
            if (!buttonOrigins.ContainsKey(host.GetInstanceID())) return;

            float left, right, bottom, top;
            if (!VisibleBounds(out left, out right, out bottom, out top)) return;
            // Gaps stay put when a button shrinks around its own pivot, so the
            // column is measured after the scale, not multiplied by it.
            const float scale = 0.9f;
            ResetButtons(scale);
            float highest, lowest;
            if (!MeasureStack(out highest, out lowest)) return;
            float stack = highest - lowest;
            if (stack < 8f) return;

            const float topPadding = 18f;
            const float gap = 14f;
            const float bottomPadding = 20f;
            float usable = top - bottom - topPadding - gap - bottomPadding;
            if (usable < 80f) return;
            float logoRoom = usable - stack;
            if (logoRoom > (top - bottom) * 0.46f) logoRoom = (top - bottom) * 0.46f;
            if (logoRoom < 48f) logoRoom = 48f;

            float width = Mathf.Min((right - left) * 0.72f, logoRoom * aspect);
            float height = width / aspect;
            if (height > logoRoom)
            {
                height = logoRoom;
                width = height * aspect;
            }
            if (width < 8f) return;

            float anchorX = menu.rect.xMin + menu.rect.width * 0.5f;
            float anchorY = menu.rect.yMax;
            float desiredTop = top - topPadding;
            header.anchorMin = header.anchorMax = header.pivot = new Vector2(0.5f, 1f);
            header.localScale = Vector3.one;
            header.sizeDelta = new Vector2(width, height);
            header.anchoredPosition = new Vector2((left + right) * 0.5f - anchorX, desiredTop - anchorY);

            ResetButtons(scale);
            float stackTop;
            float lowestBottom;
            MeasureStack(out stackTop, out lowestBottom);
            float logoBottom = desiredTop - height;
            float shift = stackTop - (logoBottom - gap);
            float maxShift = lowestBottom - (bottom + bottomPadding);
            if (shift > maxShift) shift = maxShift;
            if (shift < 0f) shift = 0f;
            ApplyShift(scale, shift);
        }

        private void RememberButtons()
        {
            for (int i = 0; i < menu.childCount; i++)
            {
                RectTransform child = menu.GetChild(i) as RectTransform;
                if (child == null || child == header) continue;
                int id = child.GetInstanceID();
                if (!buttonOrigins.ContainsKey(id)) buttonOrigins[id] = child.anchoredPosition;
            }
        }

        private void ResetButtons(float scale)
        {
            ApplyShift(scale, 0f);
        }

        private void ApplyShift(float scale, float shift)
        {
            Vector3 buttonScale = new Vector3(scale, scale, 1f);
            for (int i = 0; i < menu.childCount; i++)
            {
                RectTransform child = menu.GetChild(i) as RectTransform;
                if (child == null || child == header) continue;
                Vector2 origin;
                if (!buttonOrigins.TryGetValue(child.GetInstanceID(), out origin)) continue;
                child.localScale = buttonScale;
                child.anchoredPosition = new Vector2(origin.x, origin.y - shift);
            }
        }

        private bool MeasureStack(out float highest, out float lowest)
        {
            highest = float.MinValue;
            lowest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < menu.childCount; i++)
            {
                RectTransform child = menu.GetChild(i) as RectTransform;
                if (child == null || child == header) continue;
                if (!buttonOrigins.ContainsKey(child.GetInstanceID())) continue;
                child.GetWorldCorners(corners);
                float childTop = menu.InverseTransformPoint(corners[1]).y;
                float childBottom = menu.InverseTransformPoint(corners[0]).y;
                if (childTop > highest) highest = childTop;
                if (childBottom < lowest) lowest = childBottom;
                found = true;
            }
            return found;
        }

        private bool VisibleBounds(out float left, out float right, out float bottom, out float top)
        {
            left = right = bottom = top = 0f;
            Canvas canvas = menu.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
            Vector2 lower;
            Vector2 upper;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(menu, Vector2.zero, cam, out lower)) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(menu, new Vector2(Screen.width, Screen.height), cam, out upper)) return false;
            left = Mathf.Min(lower.x, upper.x);
            right = Mathf.Max(lower.x, upper.x);
            bottom = Mathf.Min(lower.y, upper.y);
            top = Mathf.Max(lower.y, upper.y);
            return right - left > 100f && top - bottom > 100f;
        }

        private void PlaceCosmeticButton()
        {
            int screenKey = Screen.width * 100000 + Screen.height;
            if (screenKey == cosmeticScreen) return;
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
            float targetX = Screen.width * 0.972f;
            float targetY = Screen.height * 0.028f;
            Vector2 shifted = pivot + new Vector2(targetX - bottomRight.x, targetY - bottomRight.y);
            RectTransform parent = rect.parent as RectTransform;
            if (parent == null) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, shifted, cam, out local)) return;
            rect.localPosition = new Vector3(local.x, local.y, rect.localPosition.z);
            cosmeticScreen = screenKey;
        }
    }
}
