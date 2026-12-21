using System;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XUnity.AutoTranslator.Plugin.Core;

namespace CEGACompany
{
    internal static class InterfaceText
    {
        internal static void Install(Harmony harmony, ManualLogSource log)
        {
            try
            {
                MethodInfo setText = AccessTools.Property(typeof(TMP_Text), "text").GetSetMethod();
                if (setText == null) throw new MissingMethodException("TMP_Text", "set_text");
                harmony.Patch(setText, prefix: new HarmonyMethod(typeof(InterfaceText), "TranslateInterfaceText"));
                MethodInfo page = AccessTools.DeclaredMethod(typeof(Terminal), "TextPostProcess");
                if (page == null) throw new MissingMethodException("Terminal", "TextPostProcess");
                harmony.Patch(page, postfix: new HarmonyMethod(typeof(InterfaceText), "TranslateTerminalPage"));
                MethodInfo report = AccessTools.Method(typeof(HUDManager), "FillEndGameStats");
                if (report == null) throw new MissingMethodException("HUDManager", "FillEndGameStats");
                harmony.Patch(report, postfix: new HarmonyMethod(typeof(InterfaceText), "TranslateEndgameStamps"));
                log.LogInfo("Chat, prompts, terminal pages and the expedition report are translated line by line.");
            }
            catch (Exception error)
            {
                log.LogWarning("Interface translation hook: " + error.Message);
            }
        }

        // After the contract report hook, so its note cleanup still sees the English source.
        [HarmonyPriority(400)]
        private static void TranslateInterfaceText(TMP_Text __instance, ref string value)
        {
            if (string.IsNullOrEmpty(value) || __instance == null) return;
            try
            {
                if (__instance.GetComponentInParent(typeof(TMP_InputField)) != null) return;
                HUDManager hud = HUDManager.Instance;
                if (hud != null && hud.totalValueText == __instance) return;
                StartOfRound round = StartOfRound.Instance;
                if (round != null && !round.isChallengeFile && round.profitQuotaMonitorText == __instance)
                {
                    string quota = InterfaceTextFormatting.FormatQuotaMonitor(value);
                    if (quota != null)
                    {
                        value = quota;
                        ITranslator translator = AutoTranslator.Default;
                        if (translator != null) translator.IgnoreTextComponent(__instance);
                        return;
                    }
                }
                string translated = InterfaceTextFormatting.TranslateBlock(value, Lookup);
                if (!string.IsNullOrEmpty(translated) && translated != value) value = translated;
                // Only bracketed confirmation buttons in the main menu, including late translations.
                if (__instance is TextMeshProUGUI &&
                    __instance.GetComponentInParent<Button>() != null &&
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu" &&
                    Regex.IsMatch(value, @"^\s*\[\s*(?:Confirm|Подтвердить)\s*\]\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                {
                    if (!__instance.enableAutoSizing)
                    {
                        float originalSize = __instance.fontSize;
                        __instance.fontSizeMax = originalSize;
                        __instance.fontSizeMin = originalSize * 0.65f;
                        __instance.enableAutoSizing = true;
                    }
                    __instance.enableWordWrapping = false;
                    __instance.alignment = TextAlignmentOptions.Center;
                }
            }
            catch (Exception)
            {
                return;
            }
        }

        private static void TranslateTerminalPage(ref string __result)
        {
            if (string.IsNullOrEmpty(__result)) return;
            string translated = InterfaceTextFormatting.TranslateBlock(__result, Lookup);
            if (!string.IsNullOrEmpty(translated)) __result = translated;
        }

        private static string Lookup(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            try
            {
                ITranslator translator = AutoTranslator.Default;
                string translated;
                if (translator != null && translator.TryTranslate(text, out translated) && !string.IsNullOrEmpty(translated))
                    return translated;
            }
            catch (Exception)
            {
                return text;
            }
            return text;
        }

        [HarmonyPriority(Priority.Last)]
        private static void TranslateEndgameStamps(HUDManager __instance)
        {
            try
            {
                if (__instance == null || __instance.statsUIElements == null) return;
                EndOfGameStatUIElements stats = __instance.statsUIElements;
                Cover(stats.allPlayersDeadOverlay, "НЕТ ВЫЖИВШИХ", 18f, 40f);
                if (stats.playerStates != null)
                {
                    for (int i = 0; i < stats.playerStates.Length; i++)
                    {
                        Image state = stats.playerStates[i];
                        if (state == null) continue;
                        string caption = null;
                        if (SameSprite(state.sprite, stats.deceasedIcon)) caption = "ПОГИБ";
                        else if (SameSprite(state.sprite, stats.missingIcon)) caption = "ПРОПАЛ";
                        else if (SameSprite(state.sprite, stats.aliveIcon)) caption = "ЖИВ";
                        Cover(state, caption, 10f, 18f);
                    }
                }
                Transform root = ReportRoot(stats);
                CoverReportPictures(root);
                Retranslate(root);
            }
            catch (Exception)
            {
                return;
            }
        }

        private static Transform ReportRoot(EndOfGameStatUIElements stats)
        {
            Transform start = null;
            if (stats.allPlayersDeadOverlay != null) start = stats.allPlayersDeadOverlay.transform;
            else if (stats.gradeLetter != null) start = stats.gradeLetter.transform;
            else if (stats.playerNotesText != null && stats.playerNotesText.Length > 0 && stats.playerNotesText[0] != null)
                start = stats.playerNotesText[0].transform;
            if (start == null) return null;
            Transform node = start;
            while (node.parent != null && node.parent.GetComponent<Canvas>() == null) node = node.parent;
            return node;
        }

        private static void CoverReportPictures(Transform root)
        {
            if (root == null) return;
            Transform[] nodes = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].name != "AllDead") continue;
                // Preserve the original animated NO SURVIVORS sprite; do not create a CEGA overlay.
                CoverChild(nodes[i], "Survivors", null, 18f, 40f);
                CoverChild(nodes[i], "Scrap", "ВЕСЬ ЛОМ ПОТЕРЯН", 11f, 20f);
            }
        }

        private static void CoverChild(Transform parent, string childName, string caption, float minSize, float maxSize)
        {
            Transform child = parent.Find(childName);
            if (child == null) return;
            Image image = child.GetComponent<Image>();
            if (image == null) image = child.GetComponentInChildren<Image>();
            if (image == null || image.GetComponent<TextMeshProUGUI>() != null) return;
            Cover(image, caption, minSize, maxSize);
        }

        private static void Retranslate(Transform root)
        {
            if (root == null) return;
            TextMeshProUGUI[] texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TextMeshProUGUI text = texts[i];
                if (text == null || string.IsNullOrEmpty(text.text)) continue;
                if (text.gameObject.name == "CegaStampLabel") continue;
                if (text.transform.parent != null && text.transform.parent.name == "CegaStamp") continue;
                string translated = InterfaceTextFormatting.TranslateBlock(text.text, Lookup);
                if (!string.IsNullOrEmpty(translated) && translated != text.text) text.text = translated;
            }
        }

        private static void Cover(Image image, string caption, float minSize, float maxSize)
        {
            if (image == null) return;
            Transform existing = image.transform.Find("CegaStamp");
            bool show = !string.IsNullOrEmpty(caption) && image.enabled && image.gameObject.activeInHierarchy && StampSized(image);
            if (!show)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }
            GameObject stamp = existing != null ? existing.gameObject : CreateStamp(image, minSize, maxSize);
            stamp.SetActive(true);
            TextMeshProUGUI label = stamp.GetComponentInChildren<TextMeshProUGUI>();
            if (label == null) return;
            label.fontSizeMin = minSize;
            label.fontSizeMax = maxSize;
            if (label.text != caption) label.text = caption;
        }

        private static GameObject CreateStamp(Image image, float minSize, float maxSize)
        {
            GameObject stamp = new GameObject("CegaStamp");
            stamp.transform.SetParent(image.transform, false);
            RectTransform rect = stamp.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Image plate = stamp.AddComponent<Image>();
            plate.sprite = CoverSprite();
            plate.type = Image.Type.Simple;
            plate.color = new Color(0.02f, 0.02f, 0.02f, 0.96f);
            plate.raycastTarget = false;
            GameObject labelObject = new GameObject("CegaStampLabel");
            labelObject.transform.SetParent(stamp.transform, false);
            RectTransform labelRect = labelObject.AddComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(4f, 2f);
            labelRect.offsetMax = new Vector2(-4f, -2f);
            TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.95f, 0.12f, 0.08f, 1f);
            label.enableAutoSizing = true;
            label.fontSizeMin = minSize;
            label.fontSizeMax = maxSize;
            label.fontSize = maxSize;
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Truncate;
            label.enableWordWrapping = true;
            TMP_FontAsset font = CyrillicFont();
            if (font == null && image.GetComponentInParent<HUDManager>() != null)
            {
                HUDManager hud = HUDManager.Instance;
                if (hud != null && hud.statsUIElements != null && hud.statsUIElements.gradeLetter != null)
                    font = hud.statsUIElements.gradeLetter.font;
            }
            if (font != null) label.font = font;
            return stamp;
        }

        private static bool StampSized(Image image)
        {
            Rect rect = image.rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return true;
            if (Screen.width <= 0 || Screen.height <= 0) return true;
            return rect.width < Screen.width * 0.72f && rect.height < Screen.height * 0.5f;
        }

        private static bool SameSprite(Sprite left, Sprite right)
        {
            if (left == null || right == null) return false;
            if (left == right) return true;
            return !string.IsNullOrEmpty(left.name) && left.name == right.name;
        }

        private static Sprite coverSprite;

        private static Sprite CoverSprite()
        {
            if (coverSprite != null) return coverSprite;
            Texture2D pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();
            coverSprite = Sprite.Create(pixel, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            return coverSprite;
        }

        private static TMP_FontAsset CyrillicFont()
        {
            if (TMP_Settings.fallbackFontAssets == null) return null;
            for (int i = 0; i < TMP_Settings.fallbackFontAssets.Count; i++)
            {
                TMP_FontAsset candidate = TMP_Settings.fallbackFontAssets[i];
                if (candidate != null && candidate.name == "CEGA Cyrillic Fallback") return candidate;
            }
            return null;
        }
    }

    internal static class InterfaceTextFormatting
    {
        private static readonly Regex ColorLine = new Regex(
            "^(?<open><color[^>]*>)(?<body>.*)(?<close></color>)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex PromptLine = new Regex(
            "^(?<verb>Drop|Swing)\\s+(?<item>.+?)\\s*:\\s*(?<key>\\[[^\\]]+\\])\\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex CatalogLine = new Regex(
            "^(?<lead>\\*\\s*)(?<name>.+?)(?<gap>\\s+//\\s+)(?<rest>.+?)\\s*$",
            RegexOptions.CultureInvariant);
        private static readonly Regex NoteTitle = new Regex(
            "\\*\\s*(?<title>[^<\\r\\n]+)",
            RegexOptions.CultureInvariant);
        private const string QuotaLabel = @"(?:(?:PROFIT\s+)?QUOTA|КВОТА(?:\s+ПО\s+ВЫРУЧКЕ)?)";
        private const string QuotaAmount = @"-?\d[\d,.]*";
        private static readonly Regex QuotaBlock = new Regex(
            @"^\s*" + QuotaLabel + @"\s*:?\s*\$?\s*(?<earned>" + QuotaAmount + @")\s*/\s*(?:" + QuotaLabel +
            @"\s*:?\s*)?\$?\s*(?<target>" + QuotaAmount + @")\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string FormatQuotaMonitor(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Match quota = QuotaBlock.Match(text);
            if (!quota.Success) return null;
            return "Квота\n" + quota.Groups["earned"].Value + " / " + quota.Groups["target"].Value;
        }

        internal static string TranslateBlock(string text, Func<string, string> lookup)
        {
            if (string.IsNullOrEmpty(text) || lookup == null) return text;
            if (text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0)
                return TranslateLine(text, lookup);
            string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
            string[] lines = normalized.Split(new char[] { '\n' });
            var builder = new StringBuilder(normalized.Length + 32);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) builder.Append('\n');
                builder.Append(TranslateLine(lines[i], lookup));
            }
            return builder.ToString();
        }

        private static string TranslateLine(string line, Func<string, string> lookup)
        {
            if (string.IsNullOrEmpty(line)) return line;
            string trimmed = line.Trim();
            Match color = ColorLine.Match(trimmed);
            if (color.Success)
            {
                string body = TranslateLine(color.Groups["body"].Value, lookup);
                if (body == color.Groups["body"].Value) return line;
                return color.Groups["open"].Value + body + color.Groups["close"].Value;
            }
            Match prompt = PromptLine.Match(trimmed);
            if (prompt.Success)
            {
                string verb = lookup(prompt.Groups["verb"].Value);
                string item = LookupItem(prompt.Groups["item"].Value, lookup);
                return verb + " " + item + " : " + prompt.Groups["key"].Value;
            }
            Match catalog = CatalogLine.Match(trimmed);
            if (catalog.Success)
            {
                string name = catalog.Groups["name"].Value.Trim();
                string shown = LookupItem(name, lookup);
                if (shown != name && shown.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0)
                    shown = shown + " (" + name + ")";
                string rest = lookup(catalog.Groups["rest"].Value.Trim());
                return catalog.Groups["lead"].Value + shown + catalog.Groups["gap"].Value + rest;
            }
            Match note = NoteTitle.Match(line);
            if (note.Success)
            {
                string rawTitle = note.Groups["title"].Value;
                string title = rawTitle.Trim();
                if (title.Length > 0)
                {
                    string translatedTitle = lookup(title);
                    if (translatedTitle != title)
                    {
                        int start = note.Groups["title"].Index;
                        return line.Substring(0, start) + translatedTitle + line.Substring(start + rawTitle.Length);
                    }
                }
            }
            string translated = lookup(trimmed);
            return translated == trimmed ? line : translated;
        }

        private static string LookupItem(string item, Func<string, string> lookup)
        {
            string translated = lookup(item);
            if (translated != item) return translated;
            string title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(item.ToLowerInvariant());
            if (title == item) return item;
            translated = lookup(title);
            return translated == title ? item : translated;
        }
    }
}
