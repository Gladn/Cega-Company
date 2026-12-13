using System;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using HarmonyLib;
using XUnity.AutoTranslator.Plugin.Core;

namespace CEGACompany
{
    internal static class ContractText
    {
        private const string Shared = "Y4NGZCompany.Contracts._Shared.";
        private static readonly FieldInfo TranslatedMode =
            AccessTools.Field(typeof(AutoTranslator).Assembly.GetType("XUnity.AutoTranslator.Plugin.Core.AutoTranslationPlugin"), "_isInTranslatedMode");

        internal static void Install(Harmony harmony, ManualLogSource log)
        {
            Patch(harmony, log, "ContractHudObjectivePresentation", "Escape", new[] { typeof(string) }, "Objective", null);
            Patch(harmony, log, "MoonContractShipMonitorText", "Line",
                new[] { typeof(string), typeof(string), typeof(string), typeof(string) }, "MonitorLine", null);
            Patch(harmony, log, "MoonContractsTerminalCommand", "BuildText", Type.EmptyTypes, null, "TerminalList");
            Patch(harmony, log, "MoonContractTerminalTextPatch", "Postfix",
                new[] { typeof(Terminal), typeof(string).MakeByRefType(), typeof(TerminalNode) }, null, "TerminalPage");
        }

        private static void Patch(Harmony harmony, ManualLogSource log, string typeName, string method,
            Type[] arguments, string prefix, string postfix)
        {
            try
            {
                Type type = AccessTools.TypeByName(Shared + typeName);
                if (type == null) throw new TypeLoadException(typeName);
                MethodInfo target = AccessTools.DeclaredMethod(type, method, arguments);
                if (target == null) throw new MissingMethodException(typeName, method);
                harmony.Patch(target,
                    prefix == null ? null : new HarmonyMethod(typeof(ContractText), prefix),
                    postfix == null ? null : new HarmonyMethod(typeof(ContractText), postfix));
            }
            catch (Exception error)
            {
                log.LogWarning("Contract translation hook " + typeName + "." + method + ": " + error.Message);
            }
        }

        private static string Lookup(string text)
        {
            ITranslator translator = AutoTranslator.Default;
            string translated;
            if (!string.IsNullOrEmpty(text) && translator != null &&
                (TranslatedMode == null || (bool)TranslatedMode.GetValue(translator)) &&
                translator.TryTranslate(text, out translated) && !string.IsNullOrEmpty(translated))
                return translated;
            return text;
        }

        private static void Objective(ref string __0)
        {
            __0 = ContractTextFormatting.TranslateObjective(__0, Lookup);
        }

        private static void MonitorLine(ref string __0, ref string __1)
        {
            if (__0 != "ORBITING") __1 = ContractTextFormatting.TranslateObjective(__1, Lookup);
            __0 = Lookup(__0);
        }

        private static void TerminalList(ref string __result)
        {
            __result = ContractTextFormatting.TranslateTerminal(__result, Lookup);
        }

        private static void TerminalPage(ref string __1)
        {
            __1 = ContractTextFormatting.TranslateTerminal(__1, Lookup);
        }
    }

    internal static class ContractTextFormatting
    {
        internal static string TranslateObjective(string text, Func<string, string> lookup)
        {
            string translated = lookup(text);
            if (text == null || translated != text || !text.Contains(" · ")) return translated;
            string[] parts = text.Split(new[] { " · " }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++) parts[i] = lookup(parts[i]);
            return string.Join(" · ", parts);
        }

        private static readonly Regex TerminalLines = new Regex(
            @"^(?:(?<label>Contract): (?<name>[^\r\n<]+?)(?<moon> — [^\r\n]+)|(?<header>CONTRACTS|No moon contracts are listed right now\.|The contract list is unavailable right now\.))(?=\r?$)",
            RegexOptions.IgnoreCase | RegexOptions.Multiline);
        private static readonly Regex TerminalTags = new Regex(@"<color=#00D7E6>\[(?<name>[^\]\r\n]+)\]</color>");

        internal static string TranslateTerminal(string text, Func<string, string> lookup)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string lines = TerminalLines.Replace(text, match => match.Groups["header"].Success
                ? lookup(match.Value)
                : lookup(match.Groups["label"].Value) + ": " + lookup(match.Groups["name"].Value) + match.Groups["moon"].Value);
            return TerminalTags.Replace(lines, match => "<color=#00D7E6>[" + lookup(match.Groups["name"].Value) + "]</color>")
                .Replace("CONTRACT: <color=#00D7E6>", lookup("CONTRACT") + ": <color=#00D7E6>");
        }
    }
}
