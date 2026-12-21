using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Unity.Netcode;

namespace CEGACompany
{
    internal static class RollingGiantDisconnectFix
    {
        internal static void Install(Harmony harmony)
        {
            Type type = AccessTools.TypeByName("RollingGiant.Settings.CustomConfig");
            if (type == null) return;
            MethodInfo target = AccessTools.DeclaredMethod(type, "SetCurrentAi", Type.EmptyTypes);
            if (target == null || target.ReturnType != typeof(void))
                throw new MissingMethodException(type.FullName, "SetCurrentAi");
            PatchTarget.Apply(harmony, typeof(RollingGiantDisconnectFix), target, transpiler: "GuardNetworkChecks");
        }

        internal static IEnumerable<CodeInstruction> GuardNetworkChecks(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo host = AccessTools.PropertyGetter(typeof(NetworkManager), "IsHost");
            MethodInfo server = AccessTools.PropertyGetter(typeof(NetworkManager), "IsServer");
            MethodInfo safeHost = AccessTools.Method(typeof(RollingGiantDisconnectFix), "IsHostAvailable");
            MethodInfo safeServer = AccessTools.Method(typeof(RollingGiantDisconnectFix), "IsServerAvailable");
            var code = new List<CodeInstruction>(instructions);
            int hosts = 0, servers = 0;
            foreach (CodeInstruction instruction in code)
            {
                if (instruction.opcode != OpCodes.Callvirt) continue;
                if (instruction.operand as MethodInfo == host)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = safeHost;
                    hosts++;
                }
                else if (instruction.operand as MethodInfo == server)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = safeServer;
                    servers++;
                }
            }
            if (hosts != 1 || servers != 1)
                throw new InvalidProgramException("Unsupported RollingGiant network checks.");
            return code;
        }

        internal static bool IsHostAvailable(NetworkManager manager)
        {
            return manager != null && manager.IsHost;
        }

        internal static bool IsServerAvailable(NetworkManager manager)
        {
            return manager != null && manager.IsServer;
        }
    }
}
