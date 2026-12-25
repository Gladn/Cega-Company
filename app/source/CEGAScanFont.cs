using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace CEGACompany
{
    internal static class ScanFont
    {
        private sealed class OriginalFont
        {
            internal TMP_FontAsset Font;
            internal Material Material;
        }

        private static TMP_FontAsset fallback;
        private static ManualLogSource log;
        private static bool warned;
        private static int sequence;
        private static readonly Dictionary<TMP_Text, OriginalFont> originals = new Dictionary<TMP_Text, OriginalFont>();

        internal static void Install(Harmony harmony, TMP_FontAsset font, ManualLogSource logger)
        {
            fallback = font;
            log = logger;
            MethodInfo update = AccessTools.DeclaredMethod(typeof(HUDManager), "UpdateScanNodes");
            if (update == null) throw new MissingMethodException("HUDManager.UpdateScanNodes");
            harmony.Patch(update, transpiler: new HarmonyMethod(typeof(ScanFont), "PatchScanText"));
        }

        private static IEnumerable<CodeInstruction> PatchScanText(IEnumerable<CodeInstruction> input)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(input);
            MethodInfo setter = AccessTools.PropertySetter(typeof(TMP_Text), "text");
            MethodInfo replace = AccessTools.Method(typeof(ScanFont), "SetScanText");
            int matches = 0;
            for (int i = 1; i < code.Count; i++)
            {
                FieldInfo field = code[i - 1].operand as FieldInfo;
                if (field == null || field.DeclaringType != typeof(ScanNodeProperties) ||
                    (field.Name != "headerText" && field.Name != "subText") || !Equals(code[i].operand, setter)) continue;
                code[i].opcode = OpCodes.Call;
                code[i].operand = replace;
                matches++;
            }
            if (matches != 2) throw new InvalidProgramException("Expected two scan text assignments");
            return code;
        }

        // Scan labels are pooled. Restore the original font when the label is reused for another item.
        private static void SetScanText(TMP_Text text, string value)
        {
            if (text == null) return;
            bool needsFont = fallback != null && value != null &&
                value.IndexOf("Шлёпок", StringComparison.OrdinalIgnoreCase) >= 0;
            try
            {
                OriginalFont original;
                if (needsFont)
                {
                    if (!originals.ContainsKey(text))
                    {
                        if (originals.Count > 64)
                        {
                            List<TMP_Text> dead = new List<TMP_Text>();
                            foreach (var entry in originals) if (entry.Key == null) dead.Add(entry.Key);
                            foreach (TMP_Text entry in dead) originals.Remove(entry);
                        }
                        originals.Add(text, new OriginalFont { Font = text.font, Material = text.fontSharedMaterial });
                        text.font = fallback;
                        text.fontSharedMaterial = fallback.material;
                        if (log != null) log.LogInfo("CEGA outcome: Shlyopok.Result op=scan-" + unchecked(++sequence)
                            + " stage=assigned action=scan_font reasonCode=ready");
                    }
                }
                else if (originals.TryGetValue(text, out original))
                {
                    text.font = original.Font;
                    if (original.Material != null) text.fontSharedMaterial = original.Material;
                    originals.Remove(text);
                }
            }
            catch (Exception error)
            {
                if (!warned && log != null)
                {
                    log.LogInfo("CEGA outcome: Shlyopok.Result op=scan-" + unchecked(++sequence)
                        + " stage=rejected action=scan_font reasonCode=exception");
                    log.LogWarning("Could not apply scan font: " + error.Message);
                }
                warned = true;
            }
            text.text = value;
        }

        internal static void Clear()
        {
            foreach (var entry in originals)
                if (entry.Key != null)
                {
                    entry.Key.font = entry.Value.Font;
                    if (entry.Value.Material != null) entry.Key.fontSharedMaterial = entry.Value.Material;
                }
            originals.Clear();
            fallback = null;
            log = null;
        }
    }
}
