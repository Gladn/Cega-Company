using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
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
            MethodInfo text = AccessTools.Property(typeof(TMP_Text), "text").GetSetMethod();
            if (text != null)
                harmony.Patch(text, prefix: new HarmonyMethod(typeof(ContractText), "TranslatePerformanceText"));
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

        [HarmonyPriority(Priority.First)]
        private static void TranslatePerformanceText(ref string __0)
        {
            if (string.IsNullOrEmpty(__0) || !ContractTextFormatting.MightBeReport(__0)) return;
            string notes = ContractTextFormatting.NormalizePerformanceNotes(__0);
            if (notes != __0)
            {
                __0 = notes;
                return;
            }
            if (__0.IndexOf("Collected:", StringComparison.OrdinalIgnoreCase) >= 0)
                __0 = ContractTextFormatting.CollectedValue.Replace(__0, "Собрано: $1 кр.");
            __0 = ContractTextFormatting.TranslateReportTitle(__0, Lookup);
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

        internal static readonly Regex CollectedValue = new Regex(
            @"(?i)Collected:\s*\$(\d+)", RegexOptions.CultureInvariant);
        private static readonly Regex PerformanceNotes = new Regex(
            @"^(?i)(?:Notes:|Примечания:)\s*\$?(?<scrap>\d[\d,]*)\s+scrap delivered(?:\s+Passed\s+(?<grade>\S+)\s+and collected\s+\$?(?<taken>\d[\d,]*))?\.?\s*$",
            RegexOptions.CultureInvariant);
        private static readonly Regex HeaderLine = new Regex(
            @"^(?i)(?:Notes|Примечания)\s*:\s*(?<rest>.*)$", RegexOptions.CultureInvariant);

        internal static bool MightBeReport(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (text.IndexOf("scrap delivered", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (text.IndexOf("Collected:", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (text.IndexOf("Notes:", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (text.IndexOf("Примечания", StringComparison.Ordinal) >= 0) return true;
            return text.IndexOf(" · ", StringComparison.Ordinal) >= 0;
        }

        internal static string TranslateReportTitle(string text, Func<string, string> lookup)
        {
            if (string.IsNullOrEmpty(text) || lookup == null) return text;
            int split = text.IndexOf(" · ", StringComparison.Ordinal);
            if (split <= 0 || split + 3 >= text.Length) return text;
            string status = text.Substring(split + 3);
            if (status != "FAILURE" && status != "SUCCESSFUL" && status != "FULFILLED" && status != "VOIDED")
                return text;
            return lookup(text.Substring(0, split)) + " · " + lookup(status);
        }

        internal static string NormalizePerformanceNotes(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("scrap delivered", StringComparison.OrdinalIgnoreCase) < 0)
                return text;
            string flat = text.Replace("\r", " ").Replace("\n", " ").Trim();
            while (flat.IndexOf("  ", StringComparison.Ordinal) >= 0) flat = flat.Replace("  ", " ");
            bool headed = flat.StartsWith("Notes:", StringComparison.OrdinalIgnoreCase)
                || flat.StartsWith("Примечания:", StringComparison.OrdinalIgnoreCase);
            while (flat.StartsWith("Notes:", StringComparison.OrdinalIgnoreCase)
                || flat.StartsWith("Примечания:", StringComparison.OrdinalIgnoreCase))
            {
                int colon = flat.IndexOf(':');
                flat = colon < 0 ? string.Empty : flat.Substring(colon + 1).Trim();
            }
            if (flat.StartsWith(">", StringComparison.Ordinal)) flat = flat.Substring(1).Trim();
            Match match = PerformanceNotes.Match("Notes: " + flat);
            if (!match.Success) return CollapseNotesHeader(text);
            string body = "Сдано лома: " + match.Groups["scrap"].Value;
            if (match.Groups["grade"].Success)
                body += "\nОценка " + match.Groups["grade"].Value + ", собрано " + match.Groups["taken"].Value + " кр.";
            return headed ? "Примечания:\n" + body : body;
        }

        private static string CollapseNotesHeader(string text)
        {
            string[] lines = text.Replace("\r", "").Split('\n');
            bool headed = false;
            var kept = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                Match header = HeaderLine.Match(line);
                if (!header.Success)
                {
                    if (line.Length > 0) kept.Add(lines[i]);
                    continue;
                }
                string rest = header.Groups["rest"].Value.Trim();
                if (!headed)
                {
                    kept.Add("Примечания:");
                    headed = true;
                    if (rest.Length > 0) kept.Add(rest);
                }
                else if (rest.Length > 0)
                {
                    kept.Add(rest);
                }
            }
            return kept.Count == 0 ? text : string.Join("\n", kept.ToArray());
        }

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
