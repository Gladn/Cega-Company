using GameNetcodeStuff;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    internal static class PickupParentFix
    {
        internal static void Install(Harmony harmony)
        {
            PatchTarget.Apply(harmony, typeof(PickupParentFix), PatchTarget.RequireMethod(typeof(PlayerControllerB), "GrabObjectClientRpc"), null, null, "LocalPickupParenting");
        }

        private static IEnumerable<CodeInstruction> LocalPickupParenting(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo parent = AccessTools.Method(typeof(Transform), "SetParent", new Type[] { typeof(Transform), typeof(bool) });
            int count = 0;
            foreach (CodeInstruction i in instructions) { if (i.Calls(parent)) { i.opcode = OpCodes.Call; i.operand = AccessTools.Method(typeof(PickupParentFix), "SetLocalItemParent"); count++; } yield return i; }
            if (count != 2) throw new InvalidProgramException("Unexpected pickup reparenting sites.");
        }
        private static void SetLocalItemParent(Transform item, Transform parent, bool keepWorld)
        {
            if (item == null) return;
            NetworkObject network = item.GetComponent<NetworkObject>();
            GrabbableObject grab = item.GetComponent<GrabbableObject>();
            bool localInventoryMove = grab != null && network != null && network.IsSpawned && !grab.IsServer && network.AutoObjectParentSync;
            if (!localInventoryMove) { item.SetParent(parent, keepWorld); return; }
            // Only this game's local inventory transform adjustment is excluded
            // from automatic NGO parent sync. No ownership or ServerRpc permission changes.
            network.AutoObjectParentSync = false;
            try { item.SetParent(parent, keepWorld); }
            finally { network.AutoObjectParentSync = true; }
        }
    }
}
