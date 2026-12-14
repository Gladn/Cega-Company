using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace CEGACompany
{
    internal static class ExtractionAudioFix
    {
        private static FieldInfo extractionProp, extractionClips, extractionAudio;

        internal static void Install(Harmony harmony)
        {
            Type extraction = PatchTarget.RequireType("MoreShipUpgrades.UpgradeComponents.Items.Contracts.Extraction.ExtractPlayerScript");
            extractionProp = PatchTarget.RequireField(extraction, "prop"); extractionClips = PatchTarget.RequireField(extraction, "clipDict");
            extractionAudio = PatchTarget.RequireField(extraction, "audio");
            MethodInfo iterator = PatchTarget.RequireMethod(extraction, "AudioStream");
            var attribute = (System.Runtime.CompilerServices.IteratorStateMachineAttribute)Attribute.GetCustomAttribute(iterator, typeof(System.Runtime.CompilerServices.IteratorStateMachineAttribute));
            if (attribute == null) throw new MissingMemberException("Extraction AudioStream state machine missing.");
            PatchTarget.Apply(harmony, typeof(ExtractionAudioFix), PatchTarget.RequireMethod(attribute.StateMachineType, "MoveNext"), null, null, "CorrectExtractionSoundType");
            PatchTarget.Apply(harmony, typeof(ExtractionAudioFix), PatchTarget.RequireMethod(extraction, "PlayAudioLocal"), "ValidExtractionAudio");
        }

        private static IEnumerable<CodeInstruction> CorrectExtractionSoundType(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var list = new List<CodeInstruction>(instructions); int count = 0;
            FieldInfo owner = PatchTarget.RequireField(__originalMethod.DeclaringType, "<>4__this");
            for (int n = 0; n < list.Count; n++)
            {
                CodeInstruction i = list[n];
                MethodInfo called = n + 1 < list.Count ? list[n + 1].operand as MethodInfo : null;
                if (i.opcode == OpCodes.Ldstr && (string)i.operand == "lost" && called != null && called.Name == "PlayAudioClientRpc")
                {
                    i.opcode = OpCodes.Ldarg_0; i.operand = null; yield return i;
                    yield return new CodeInstruction(OpCodes.Ldfld, owner);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ExtractionAudioFix), "ExtractionSoundType")); count++;
                }
                else yield return i;
            }
            if (count != 1) throw new InvalidProgramException("Unexpected extraction audio iterator.");
        }
        private static string ExtractionSoundType(object owner)
        { var prop = extractionProp.GetValue(owner) as GrabbableObject; return prop != null && prop.isHeld ? "held" : (prop != null && prop.isInShipRoom ? "safe" : "lost"); }
        private static bool ValidExtractionAudio(object __instance, int __0, string __1)
        {
            var clips = extractionClips.GetValue(null) as IDictionary;
            AudioClip[] pool = __1 != null && clips != null && clips.Contains(__1) ? clips[__1] as AudioClip[] : null;
            if (pool != null && __0 >= 0 && __0 < pool.Length && pool[__0] != null && extractionAudio.GetValue(__instance) as AudioSource != null && extractionProp.GetValue(__instance) as GrabbableObject != null && RoundManager.Instance != null) return true;
            FixLog.Warn("extraction:" + __1, "Skipped invalid extraction audio index " + __0 + " for '" + __1 + "'; no substitute clip selected."); return false;
        }
    }
}
