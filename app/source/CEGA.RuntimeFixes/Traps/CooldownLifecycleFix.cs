using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace CEGACompany
{
    internal static class CooldownLifecycleFix
    {
        internal static void Install(Harmony harmony)
        {
            Type trigger = AccessTools.TypeByName("CodeRebirth.src.MiscScripts.BetterCooldownTrigger");
            if (trigger == null) return;
            PatchTarget.Apply(harmony, typeof(CooldownLifecycleFix), PatchTarget.RequireMethod(trigger, "OnEnable"), "CanEnable");
            PatchTarget.Apply(harmony, typeof(CooldownLifecycleFix), PatchTarget.RequireMethod(trigger, "OnDisable"),
                transpiler: "GuardUnsubscribe");
        }

        static bool CanEnable()
        {
            var round = StartOfRound.Instance;
            return round != null && round.allPlayerScripts != null && round.playerTeleportedEvent != null;
        }

        static bool HasTeleportEvent()
        {
            var round = StartOfRound.Instance;
            return round != null && round.playerTeleportedEvent != null;
        }

        // Menu clones have no round. Still stop coroutines and clear the four local dictionaries.
        internal static IEnumerable<CodeInstruction> GuardUnsubscribe(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = new List<CodeInstruction>(instructions);
            MethodInfo getRound = AccessTools.PropertyGetter(typeof(StartOfRound), "Instance");
            FieldInfo teleport = PatchTarget.RequireField(typeof(StartOfRound), "playerTeleportedEvent");
            int branch = -1;
            for (int i = 0; i + 1 < code.Count; i++)
            {
                if (getRound == null || !code[i].Calls(getRound) || code[i + 1].opcode != OpCodes.Ldfld ||
                    code[i + 1].operand as FieldInfo != teleport) continue;
                if (branch >= 0) throw new InvalidProgramException("Ambiguous CodeRebirth cleanup.");
                branch = i;
            }
            if (branch < 0 || code[code.Count - 1].opcode != OpCodes.Ret)
                throw new InvalidProgramException("Unsupported CodeRebirth cleanup.");
            Label done = generator.DefineLabel();
            code[code.Count - 1].labels.Add(done);
            code.Insert(branch, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(CooldownLifecycleFix), "HasTeleportEvent")));
            code.Insert(branch + 1, new CodeInstruction(OpCodes.Brfalse, done));
            return code;
        }
    }
}
