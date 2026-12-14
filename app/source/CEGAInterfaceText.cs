using System;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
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
                log.LogInfo("Chat, prompts and terminal pages are translated line by line.");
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
                string translated = InterfaceTextFormatting.TranslateBlock(value, Lookup);
                if (!string.IsNullOrEmpty(translated) && translated != value) value = translated;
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

        internal static string TranslateBlock(string text, Func<string, string> lookup)
        {
            if (string.IsNullOrEmpty(text) || lookup == null || text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0)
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
