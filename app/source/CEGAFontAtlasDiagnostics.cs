using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CEGACompany
{
    internal static class FontAtlasDiagnostics
    {
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static string sceneName = "";
        private static int repeats;
        private static ManualLogSource log;
        [ThreadStatic] private static TMP_Text currentText;
        private static TMP_FontAsset fallback;
        private static TMP_FontAsset failedFont;
        private static Texture2D failedAtlas;
        private static readonly HashSet<uint> failedGlyphs = new HashSet<uint>();

        internal static void SetFallback(TMP_FontAsset font)
        {
            fallback = font;
            failedFont = null;
            failedAtlas = null;
            failedGlyphs.Clear();
        }

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            MethodInfo target = AccessTools.Method(typeof(TMP_FontAsset), "TryAddCharacterInternal");
            if (target == null) throw new MissingMethodException("TMP_FontAsset.TryAddCharacterInternal");
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(FontAtlasDiagnostics), "CanTryAdd"),
                transpiler: new HarmonyMethod(typeof(FontAtlasDiagnostics), "RouteAtlasWarning"));
            foreach (Type type in new[] { typeof(TextMeshPro), typeof(TextMeshProUGUI) })
            {
                MethodInfo render = AccessTools.Method(type, "SetArraySizes");
                if (render == null) continue;
                harmony.Patch(render, prefix: new HarmonyMethod(typeof(FontAtlasDiagnostics), "Remember"),
                    finalizer: new HarmonyMethod(typeof(FontAtlasDiagnostics), "Restore"));
            }
        }

        private static void Remember(TMP_Text __instance, out TMP_Text __state)
        {
            __state = currentText;
            currentText = __instance;
        }

        private static void Restore(TMP_Text __state) { currentText = __state; }

        // TMP already checked the character table. A failed dynamic add returns
        // false and null so TMP can keep its normal font fallback order.
        private static bool CanTryAdd(TMP_FontAsset __instance, uint __0, ref TMP_Character __1, ref bool __result)
        {
            if (!ReferenceEquals(__instance, failedFont) || !failedGlyphs.Contains(__0) ||
                failedAtlas == null || fallback == null || !fallback.HasCharacter((int)__0)) return true;
            Texture2D[] atlases = __instance.atlasTextures;
            int index = __instance.atlasTextureCount - 1;
            if (atlases == null || index < 0 || index >= atlases.Length ||
                !ReferenceEquals(atlases[index], failedAtlas) || failedAtlas.isReadable) return true;
            __1 = null;
            __result = false;
            return false;
        }

        private static IEnumerable<CodeInstruction> RouteAtlasWarning(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.Method(typeof(UnityEngine.Debug), "LogWarning",
                new[] { typeof(object), typeof(UnityEngine.Object) });
            MethodInfo replacement = AccessTools.Method(typeof(FontAtlasDiagnostics), "LogAtlasWarning");
            int matches = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (!instruction.Calls(original))
                {
                    yield return instruction;
                    continue;
                }
                matches++;
                instruction.opcode = OpCodes.Ldarg_0;
                instruction.operand = null;
                yield return instruction;
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Call, replacement);
            }
            if (matches != 1) throw new InvalidProgramException("Expected one TextMeshPro atlas warning site.");
        }

        private static void LogAtlasWarning(object original, UnityEngine.Object atlas, TMP_FontAsset font, uint unicode)
        {
            try
            {
                // Remember only actual failed writes for Cyrillic present in our
                // static font. Never change another mod's atlas or missing-glyph table.
                Texture2D texture = atlas as Texture2D;
                if (unicode >= 0x0400 && unicode <= 0x04ff && texture != null && !texture.isReadable &&
                    fallback != null && fallback.HasCharacter((int)unicode))
                {
                    if (!ReferenceEquals(font, failedFont) || !ReferenceEquals(texture, failedAtlas))
                        failedGlyphs.Clear();
                    failedFont = font;
                    failedAtlas = texture;
                    failedGlyphs.Add(unicode);
                }
                string scene = SceneManager.GetActiveScene().name;
                if (scene != sceneName)
                {
                    if (repeats > 0 && log != null) log.LogWarning("CEGA telemetry: font atlas repeated warnings=" + repeats.ToString());
                    reported.Clear();
                    sceneName = scene;
                    repeats = 0;
                }
                string asset = font == null ? "(missing)" : font.name;
                string screen = TextObject(currentText);
                string key = scene + "|" + asset + "|" + screen + "|U+" + unicode.ToString("X4");
                if (!reported.Add(key)) { repeats++; return; }
                if (reported.Count > 48) return;
                MethodBase caller = new StackFrame(3, false).GetMethod();
                log.LogWarning("CEGA telemetry: font atlas unreadable | scene=" + scene + " | object=" + screen +
                    " | font=" + asset + " | atlas=" + (atlas == null ? "(missing)" : atlas.name) +
                    " | glyph=U+" + unicode.ToString("X4") +
                    " | caller=" + (caller == null || caller.DeclaringType == null ? "(unknown)" : caller.DeclaringType.FullName + "." + caller.Name));
            }
            catch (Exception) { UnityEngine.Debug.LogWarning(original, atlas); }
        }

        private static string TextObject(TMP_Text text)
        {
            if (text == null) return "(outside text generation)";
            string path = "";
            for (Transform node = text.transform; node != null; node = node.parent)
            {
                if (node.GetComponent<GameNetcodeStuff.PlayerControllerB>() != null) return "(player UI)";
                if (path.Length < 150) path = node.name + "/" + path;
            }
            return path.TrimEnd('/');
        }
    }
}
