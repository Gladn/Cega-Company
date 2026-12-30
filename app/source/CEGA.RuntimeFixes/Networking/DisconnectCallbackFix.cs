using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Unity.Netcode;

namespace CEGACompany
{
    internal static class DisconnectCallbackFix
    {
        internal static void InstallCats(Harmony harmony)
        {
            Install(harmony, "NeedyCats.NeedyCatProp", "OnDestroy", "GuardCatCleanup");
        }

        internal static void InstallCruiser(Harmony harmony)
        {
            Install(harmony, "CruiserImproved.Network.NetworkSync", "Cleanup", "GuardCruiserCleanup");
        }

        internal static void InstallUnlocks(Harmony harmony)
        {
            Install(harmony, "LethalMoonUnlocks.NetworkManager", "IsServer", "GuardServer");
        }

        static void Install(Harmony harmony, string typeName, string method, string guard)
        {
            Type type = AccessTools.TypeByName(typeName);
            if (type == null) return;
            MethodInfo target = AccessTools.DeclaredMethod(type, method, Type.EmptyTypes);
            if (target == null) throw new MissingMethodException(typeName, method);
            PatchTarget.Apply(harmony, typeof(DisconnectCallbackFix), target, transpiler: guard);
        }

        static IEnumerable<CodeInstruction> GuardCatCleanup(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceCall(instructions, "remove_OnClientConnectedCallback", "RemoveConnect");
        }

        static IEnumerable<CodeInstruction> GuardCruiserCleanup(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceCall(instructions, "remove_OnClientDisconnectCallback", "RemoveDisconnect");
        }

        static IEnumerable<CodeInstruction> GuardServer(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceCall(instructions, "get_IsServer", "IsServer");
        }

        // Only replace the dereference. The base destructor and local state reset still run.
        static IEnumerable<CodeInstruction> ReplaceCall(IEnumerable<CodeInstruction> instructions, string name, string guard)
        {
            MethodInfo target = AccessTools.Method(typeof(NetworkManager), name);
            MethodInfo replacement = AccessTools.Method(typeof(DisconnectCallbackFix), guard);
            var code = new List<CodeInstruction>(instructions);
            int matches = 0;
            foreach (CodeInstruction instruction in code)
            {
                if (target == null || instruction.opcode != OpCodes.Callvirt || instruction.operand as MethodInfo != target) continue;
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
                matches++;
            }
            if (matches != 1) throw new InvalidProgramException("Unsupported network callback: " + name);
            return code;
        }

        static void RemoveConnect(NetworkManager manager, Action<ulong> callback)
        {
            if (manager != null) manager.OnClientConnectedCallback -= callback;
        }

        static void RemoveDisconnect(NetworkManager manager, Action<ulong> callback)
        {
            if (manager != null) manager.OnClientDisconnectCallback -= callback;
        }

        static bool IsServer(NetworkManager manager) { return manager != null && manager.IsServer; }
    }
}
