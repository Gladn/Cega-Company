using BepInEx.Logging;
using HarmonyLib;
using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace CEGACompany
{
    internal static class PrefabRegistrationFix
    {
        private static ManualLogSource log;
        private static readonly HashSet<string> reported = new HashSet<string>();

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            PatchTarget.Apply(harmony, typeof(PrefabRegistrationFix), PatchTarget.RequireMethod(typeof(NetworkPrefabs), "AddPrefabRegistration"), "SkipIdenticalPrefab");
        }

        private static bool SkipIdenticalPrefab(NetworkPrefabs __instance, NetworkPrefab __0, ref bool __result)
        {
            if (__0 == null || __0.Prefab == null || __0.Override != NetworkPrefabOverride.None) return true;
            NetworkPrefab existing;
            uint hash;
            try { hash = __0.SourcePrefabGlobalObjectIdHash; }
            catch (InvalidOperationException) { return true; } // let Validate report malformed entries
            if (hash == 0) return true;
            if (!__instance.NetworkPrefabOverrideLinks.TryGetValue(hash, out existing)) return true;
            if (existing.Override == NetworkPrefabOverride.None && existing.Prefab == __0.Prefab)
            {
                // The original rejects this duplicate too. Avoid the redundant
                // registration, without modifying hashes or admitting conflicts.
                __result = false;
                if (reported.Add("duplicate:" + hash)) log.LogInfo("Skipped repeated registration of the same prefab: " + __0.Prefab.name + " (" + hash + ")");
                return false;
            }
            if (reported.Add("collision:" + hash))
                log.LogError("Different prefabs share network hash " + hash + ": " +
                    (existing.Prefab == null ? "<null>" : existing.Prefab.name) + " / " + __0.Prefab.name +
                    ". Original rejection retained; all peers must use identical content.");
            return true;
        }
    }
}
