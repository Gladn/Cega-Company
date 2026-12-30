using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace CEGACompany
{
    internal static class CatSaveIndexFix
    {
        internal static void Install(Harmony harmony)
        {
            Type cat = AccessTools.TypeByName("NeedyCats.NeedyCatProp");
            if (cat == null) return;
            MethodInfo load = PatchTarget.RequireMethod(cat, "NetworkSafeLoadItemSaveData");
            MethodInfo move = AccessTools.EnumeratorMoveNext(load);
            if (move == null) throw new MissingMethodException(cat.FullName, "NetworkSafeLoadItemSaveData.MoveNext");
            PatchTarget.Apply(harmony, typeof(CatSaveIndexFix), move, transpiler: "CheckNameIndex");
        }

        // 1.2.5 tests index <= CatNames.Length. Keep the mod's own server-side
        // fallback and its material/name RPCs, changing only the boundary.
        internal static IEnumerable<CodeInstruction> CheckNameIndex(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            int matches = 0;
            for (int i = 3; i < code.Count; i++)
            {
                FieldInfo names = code[i - 3].operand as FieldInfo;
                if (code[i - 3].opcode != OpCodes.Ldfld || names == null || names.Name != "CatNames" ||
                    !names.FieldType.IsArray || code[i - 2].opcode != OpCodes.Ldlen ||
                    code[i - 1].opcode != OpCodes.Conv_I4) continue;
                if (code[i].opcode == OpCodes.Ble_S) code[i].opcode = OpCodes.Blt_S;
                else if (code[i].opcode == OpCodes.Ble) code[i].opcode = OpCodes.Blt;
                else continue;
                matches++;
            }
            if (matches != 1) throw new InvalidProgramException("Unsupported NeedyCats save format.");
            return code;
        }
    }
}
