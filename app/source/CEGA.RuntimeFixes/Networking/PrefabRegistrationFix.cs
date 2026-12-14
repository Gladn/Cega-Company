using BepInEx.Logging;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CEGACompany
{
    internal static class PrefabRegistrationFix
    {
        private static ManualLogSource log;
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly HashSet<uint> poisonedHashes = new HashSet<uint>();
        private static int registrationSequence;
        private static int zeroHashEntries;
        private static int conflictEntries;
        private static string lastMapKey;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            reported.Clear();
            poisonedHashes.Clear();
            registrationSequence = 0;
            zeroHashEntries = 0;
            conflictEntries = 0;
            lastMapKey = null;
            PatchTarget.Apply(harmony, typeof(PrefabRegistrationFix),
                PatchTarget.RequireMethod(typeof(NetworkPrefabs), "AddPrefabRegistration"), "SkipIdenticalPrefab");
            MethodInfo lobby = AccessTools.DeclaredMethod(typeof(StartOfRound), "Start");
            if (lobby != null)
                harmony.Patch(lobby, postfix: new HarmonyMethod(typeof(PrefabRegistrationFix), "LogLobbyNetworkMap"));
            MethodInfo generateLevel = AccessTools.DeclaredMethod(typeof(RoundManager), "GenerateNewLevelClientRpc",
                new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(int[]) });
            if (generateLevel != null)
                harmony.Patch(generateLevel, postfix: new HarmonyMethod(typeof(PrefabRegistrationFix), "LogLevelNetworkMap"));
        }

        private static bool SkipIdenticalPrefab(NetworkPrefabs __instance, NetworkPrefab __0, ref bool __result)
        {
            registrationSequence++;
            if (__0 == null || __0.Prefab == null || __0.Override != NetworkPrefabOverride.None) return true;
            uint hash;
            try { hash = __0.SourcePrefabGlobalObjectIdHash; }
            catch (InvalidOperationException) { return true; } // let Validate report malformed entries

            if (hash == 0 || poisonedHashes.Contains(hash))
            {
                if (hash == 0) zeroHashEntries++;
                uint stable = FreeHash(__instance, __0, StableHash(__0.Prefab));
                if (stable == 0 || !AssignHash(__0, stable))
                {
                    if (reported.Add("unchanged:" + __0.Prefab.name) && log != null)
                        log.LogWarning("Could not retarget network hash for " + __0.Prefab.name + "; left unchanged so registration is not split.");
                    return true;
                }
                hash = stable;
                if (reported.Add("stable:" + __0.Prefab.name + ":" + stable) && log != null)
                    log.LogWarning("Assigned stable network hash " + stable + " to " + __0.Prefab.name +
                        " | scene=" + ResolveSceneName(__0.Prefab) + " | caller=" + ResolveCaller() +
                        " | components=[" + DescribePrefab(__0.Prefab) + "].");
            }

            NetworkPrefab existing;
            if (!__instance.NetworkPrefabOverrideLinks.TryGetValue(hash, out existing)) return true;

            if (hash != 0 && existing.Override == NetworkPrefabOverride.None && existing.Prefab == __0.Prefab)
            {
                // The original rejects this duplicate too. Avoid the redundant
                // registration, without modifying hashes or admitting conflicts.
                __result = false;
                if (reported.Add("duplicate:" + hash) && log != null)
                    log.LogInfo("Skipped repeated registration of the same prefab: " + __0.Prefab.name + " (" + hash + ")");
                return false;
            }

            string existingName = existing.Prefab == null ? "<null>" : existing.Prefab.name;
            string incomingName = __0.Prefab.name;
            string existingSig = Identity(existing.Prefab);
            string incomingSig = Identity(__0.Prefab);
            bool sameStructure = existing.Prefab != null && string.Equals(existingSig, incomingSig, StringComparison.Ordinal)
                && string.Equals(existingName, incomingName, StringComparison.Ordinal);
            bool retargeted = false;
            if (!sameStructure)
            {
                poisonedHashes.Add(hash);
                conflictEntries++;
                uint existingStable;
                uint incomingStable;
                retargeted = TryPlanPair(__instance, existing, __0, out existingStable, out incomingStable)
                    && ApplyPair(__instance, existing, __0, hash, existingStable, incomingStable);
                if (!retargeted && log != null)
                    log.LogWarning("Could not retarget colliding hash " + hash + " for " + existingName + " / " + incomingName + "; left unchanged.");
            }
            if (reported.Add("collision:" + hash + ":" + existingName + ":" + incomingName) && log != null)
            {
                int registeredCount = __instance.Prefabs != null ? __instance.Prefabs.Count : __instance.NetworkPrefabOverrideLinks.Count;
                log.LogError("Different prefabs share network hash " + hash + " at seq #" + registrationSequence +
                    " (registeredCount=" + registeredCount + ", existingIndex=" + IndexOfPrefab(__instance, existing) + "): " +
                    existingName + " / " + incomingName +
                    " | structure=" + (sameStructure ? "identical-copy" : "DIFFERENT") +
                    " | scene=" + ResolveSceneName(__0.Prefab) + " | caller=" + ResolveCaller() +
                    " | existing=[" + DescribePrefab(existing.Prefab) + "] | incoming=[" + DescribePrefab(__0.Prefab) + "]" +
                    ". " + (sameStructure ? "Duplicate prefab left for the original check." : (retargeted ? "Both prefabs received stable hashes." : "Hashes were left unchanged.")));
            }
            return true;
        }

        private static void LogLobbyNetworkMap(StartOfRound __instance)
        {
            string planet = "lobby";
            int levelId = -1;
            if (__instance != null)
            {
                levelId = __instance.currentLevelID;
                if (__instance.currentLevel != null && !string.IsNullOrEmpty(__instance.currentLevel.PlanetName))
                    planet = __instance.currentLevel.PlanetName;
            }
            WriteMap(__instance != null ? __instance.gameObject : null, 0, levelId, planet, "lobby");
        }

        private static void LogLevelNetworkMap(RoundManager __instance, int __0, int __1)
        {
            string planet = __instance != null && __instance.currentLevel != null ? __instance.currentLevel.PlanetName : null;
            WriteMap(__instance != null ? __instance.gameObject : null, __0, __1, planet, "landing");
        }

        private static void WriteMap(GameObject sceneObject, int seed, int levelId, string planet, string phase)
        {
            if (log == null) return;
            NetworkManager manager = NetworkManager.Singleton;
            NetworkPrefabs prefabs = manager != null && manager.NetworkConfig != null ? manager.NetworkConfig.Prefabs : null;
            bool isServer = manager != null && manager.IsServer;
            ulong mapHash;
            string summary = BuildNetworkMapSummary(prefabs, seed, levelId, isServer, planet, ResolveSceneName(sceneObject), phase, out mapHash);
            string key = phase + ":" + seed + ":" + levelId + ":" + mapHash.ToString("X16");
            if (lastMapKey == key) return;
            lastMapKey = key;
            log.LogInfo(summary);
        }

        internal static string BuildNetworkMapSummary(NetworkPrefabs prefabs, int seed, int levelId, bool isServer,
            string planet, string scene, string phase, out ulong mapHash)
        {
            IReadOnlyList<NetworkPrefab> list = prefabs != null ? prefabs.Prefabs : null;
            int count = list != null ? list.Count : 0;
            mapHash = ComputeNetworkMapHash(list);
            ulong canonical = ComputeCanonicalMapHash(list);
            string planetLabel = string.IsNullOrEmpty(planet) ? "unknown" : planet;
            string phaseLabel = string.IsNullOrEmpty(phase) ? "unknown" : phase;
            return "NetworkPrefab map snapshot: phase=" + phaseLabel +
                " | role=" + (isServer ? "host" : "client") +
                " | seed=" + seed + " | level=" + levelId + " (" + planetLabel + ")" +
                " | scene=" + (string.IsNullOrEmpty(scene) ? "<none>" : scene) +
                " | prefabs=" + count + " | mapHash=" + mapHash.ToString("X16") +
                " | canonicalHash=" + canonical.ToString("X16") +
                " | zeroHashes=" + zeroHashEntries + " | collisions=" + conflictEntries;
        }

        private static int IndexOfPrefab(NetworkPrefabs prefabs, NetworkPrefab existing)
        {
            IReadOnlyList<NetworkPrefab> list = prefabs != null ? prefabs.Prefabs : null;
            if (list == null || existing == null) return -1;
            for (int i = 0; i < list.Count; i++)
                if (ReferenceEquals(list[i], existing)) return i;
            return -1;
        }

        static uint StableHash(GameObject prefab)
        {
            uint hash = 2166136261;
            string text = (prefab == null ? "" : prefab.name) + "|" + Identity(prefab);
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= 16777619;
            }
            return hash == 0 ? 1u : hash;
        }

        static uint FreeHash(NetworkPrefabs list, NetworkPrefab self, uint hash)
        {
            if (list == null || self == null) return hash == 0 ? 1u : hash;
            for (int salt = 0; salt < 8; salt++)
            {
                uint candidate = salt == 0 ? hash : (hash ^ (uint)(salt * 16777619));
                if (candidate == 0) continue;
                NetworkPrefab occupied;
                if (!list.NetworkPrefabOverrideLinks.TryGetValue(candidate, out occupied)) return candidate;
                if (occupied == null || ReferenceEquals(occupied, self)) return candidate;
                if (self.Prefab != null && occupied.Prefab == self.Prefab) return candidate;
            }
            return 0;
        }

        static bool AssignHash(NetworkPrefab entry, uint hash)
        {
            if (entry == null || hash == 0) return false;
            try
            {
                PropertyInfo property = entry.GetType().GetProperty("SourcePrefabGlobalObjectIdHash");
                if (property != null && property.CanWrite) property.SetValue(entry, hash, null);
                else
                {
                    FieldInfo field = entry.GetType().GetField("prefabGlobalObjectIdHash", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field == null) return false;
                    field.SetValue(entry, hash);
                }
                return ReadHash(entry) == hash;
            }
            catch (Exception) { return false; }
        }

        static uint ReadHash(NetworkPrefab entry)
        {
            try { return entry.SourcePrefabGlobalObjectIdHash; }
            catch (InvalidOperationException) { return 0; }
        }

        static bool TryPlanPair(NetworkPrefabs list, NetworkPrefab existing, NetworkPrefab incoming, out uint existingHash, out uint incomingHash)
        {
            existingHash = 0;
            incomingHash = 0;
            if (list == null || existing == null || incoming == null || existing.Prefab == null || incoming.Prefab == null)
                return false;
            var blocked = new HashSet<uint>();
            foreach (KeyValuePair<uint, NetworkPrefab> pair in list.NetworkPrefabOverrideLinks)
            {
                if (pair.Value == null || ReferenceEquals(pair.Value, existing) || ReferenceEquals(pair.Value, incoming)) continue;
                blocked.Add(pair.Key);
            }
            bool existingFirst = string.CompareOrdinal(PlanKey(existing), PlanKey(incoming)) <= 0;
            NetworkPrefab first = existingFirst ? existing : incoming;
            NetworkPrefab second = existingFirst ? incoming : existing;
            uint firstHash = Reserve(blocked, StableHash(first.Prefab));
            if (firstHash == 0) return false;
            blocked.Add(firstHash);
            uint secondHash = Reserve(blocked, StableHash(second.Prefab));
            if (secondHash == 0 || secondHash == firstHash) return false;
            existingHash = existingFirst ? firstHash : secondHash;
            incomingHash = existingFirst ? secondHash : firstHash;
            return true;
        }

        static uint Reserve(HashSet<uint> blocked, uint hash)
        {
            for (int salt = 0; salt < 8; salt++)
            {
                uint candidate = salt == 0 ? hash : (hash ^ (uint)(salt * 16777619));
                if (candidate == 0 || blocked.Contains(candidate)) continue;
                return candidate;
            }
            return 0;
        }

        static string PlanKey(NetworkPrefab entry)
        {
            string name = entry.Prefab == null ? "" : entry.Prefab.name;
            return name + "|" + Identity(entry.Prefab);
        }

        static bool ApplyPair(NetworkPrefabs list, NetworkPrefab existing, NetworkPrefab incoming, uint shared, uint existingHash, uint incomingHash)
        {
            uint previousExisting = ReadHash(existing);
            if (!MovePrefab(list, existing, shared, existingHash)) return false;
            if (!AssignHash(incoming, incomingHash))
            {
                RestorePrefab(list, existing, existingHash, previousExisting);
                return false;
            }
            return ReadHash(existing) == existingHash && ReadHash(incoming) == incomingHash;
        }

        static void RestorePrefab(NetworkPrefabs list, NetworkPrefab entry, uint movedTo, uint original)
        {
            AssignHash(entry, original);
            if (movedTo == original) return;
            NetworkPrefab current;
            if (list.NetworkPrefabOverrideLinks.TryGetValue(movedTo, out current) && ReferenceEquals(current, entry))
                list.NetworkPrefabOverrideLinks.Remove(movedTo);
            list.NetworkPrefabOverrideLinks[original] = entry;
        }

        static bool MovePrefab(NetworkPrefabs list, NetworkPrefab entry, uint from, uint to)
        {
            if (!AssignHash(entry, to)) return false;
            if (from != to)
            {
                NetworkPrefab current;
                if (list.NetworkPrefabOverrideLinks.TryGetValue(from, out current) && ReferenceEquals(current, entry))
                    list.NetworkPrefabOverrideLinks.Remove(from);
            }
            if (!list.NetworkPrefabOverrideLinks.ContainsKey(to)) list.NetworkPrefabOverrideLinks[to] = entry;
            return ReadHash(entry) == to;
        }

        static string Identity(GameObject prefab)
        {
            if (prefab == null) return "<null>";
            Component[] components = prefab.GetComponentsInChildren<Component>(true);
            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            if (components != null)
            {
                for (int i = 0; i < components.Length; i++)
                {
                    Component c = components[i];
                    if (c == null) continue;
                    string typeName = c.GetType().Name;
                    int existingCount;
                    counts[typeName] = counts.TryGetValue(typeName, out existingCount) ? existingCount + 1 : 1;
                }
            }
            var sb = new StringBuilder();
            foreach (KeyValuePair<string, int> pair in counts)
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append(pair.Key).Append('*').Append(pair.Value);
            }
            return sb.ToString();
        }

        internal static ulong ComputeCanonicalMapHash(IReadOnlyList<NetworkPrefab> prefabs)
        {
            if (prefabs == null) return ComputeNetworkMapHash(null);
            var copy = new List<NetworkPrefab>(prefabs.Count);
            for (int i = 0; i < prefabs.Count; i++) copy.Add(prefabs[i]);
            copy.Sort(delegate(NetworkPrefab left, NetworkPrefab right)
            {
                uint leftHash = HashOrMax(left);
                uint rightHash = HashOrMax(right);
                int byHash = leftHash.CompareTo(rightHash);
                if (byHash != 0) return byHash;
                string leftName = left != null && left.Prefab != null ? left.Prefab.name : "";
                string rightName = right != null && right.Prefab != null ? right.Prefab.name : "";
                return string.CompareOrdinal(leftName, rightName);
            });
            return ComputeNetworkMapHash(copy);
        }

        static uint HashOrMax(NetworkPrefab entry)
        {
            if (entry == null) return uint.MaxValue;
            try { return entry.SourcePrefabGlobalObjectIdHash; }
            catch (InvalidOperationException) { return uint.MaxValue; }
        }

        internal static ulong ComputeNetworkMapHash(IReadOnlyList<NetworkPrefab> prefabs)
        {
            const ulong offset = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offset;
            if (prefabs == null) return hash;
            for (int i = 0; i < prefabs.Count; i++)
            {
                NetworkPrefab entry = prefabs[i];
                uint prefabHash = 0;
                string name = "<null>";
                if (entry != null)
                {
                    try { prefabHash = entry.SourcePrefabGlobalObjectIdHash; }
                    catch (InvalidOperationException) { prefabHash = uint.MaxValue; }
                    if (entry.Prefab != null && !string.IsNullOrEmpty(entry.Prefab.name)) name = entry.Prefab.name;
                }
                hash = MixInt(hash, i, prime);
                hash = MixUInt(hash, prefabHash, prime);
                for (int c = 0; c < name.Length; c++)
                {
                    hash ^= name[c];
                    hash *= prime;
                }
                hash ^= '|';
                hash *= prime;
            }
            return hash;
        }

        private static ulong MixInt(ulong hash, int value, ulong prime)
        {
            return MixUInt(hash, unchecked((uint)value), prime);
        }

        private static ulong MixUInt(ulong hash, uint value, ulong prime)
        {
            for (int b = 0; b < 4; b++)
            {
                hash ^= (value >> (b * 8)) & 0xFFU;
                hash *= prime;
            }
            return hash;
        }

        internal static string DescribePrefab(GameObject prefab)
        {
            if (prefab == null) return "<null>";
            int children = prefab.transform != null ? prefab.transform.childCount : 0;
            Component[] components = prefab.GetComponentsInChildren<Component>(true);
            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            int total = 0;
            int networkObjects = 0;
            if (components != null)
            {
                for (int i = 0; i < components.Length; i++)
                {
                    Component c = components[i];
                    if (c == null) continue;
                    total++;
                    string typeName = c.GetType().Name;
                    if (typeName == "NetworkObject") networkObjects++;
                    int existingCount;
                    counts[typeName] = counts.TryGetValue(typeName, out existingCount) ? existingCount + 1 : 1;
                }
            }
            var sb = new StringBuilder();
            sb.Append("c=").Append(total).Append(",ch=").Append(children).Append(",net=").Append(networkObjects);
            int shown = 0;
            foreach (KeyValuePair<string, int> pair in counts)
            {
                if (shown >= 8) { sb.Append(",+").Append(counts.Count - shown).Append("types"); break; }
                sb.Append(',').Append(pair.Key);
                if (pair.Value > 1) sb.Append('*').Append(pair.Value);
                shown++;
            }
            return sb.ToString();
        }

        private static string ResolveSceneName(GameObject target)
        {
            if (target != null && target.scene.IsValid() && !string.IsNullOrEmpty(target.scene.name))
                return target.scene.name;
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && !string.IsNullOrEmpty(active.name)) return active.name;
            return "<none>";
        }

        private static string ResolveCaller()
        {
            StackFrame[] frames = new StackTrace(2, false).GetFrames();
            if (frames == null) return "unknown";
            for (int i = 0; i < frames.Length; i++)
            {
                MethodBase method = frames[i].GetMethod();
                Type owner = method != null ? method.DeclaringType : null;
                if (owner == null) continue;
                string ns = owner.Namespace ?? string.Empty;
                if (ns.StartsWith("CEGACompany", StringComparison.Ordinal) ||
                    ns.StartsWith("HarmonyLib", StringComparison.Ordinal) ||
                    ns.StartsWith("MonoMod", StringComparison.Ordinal) ||
                    ns.StartsWith("Unity.Netcode", StringComparison.Ordinal))
                    continue;
                if (method.Name.StartsWith("DMD<", StringComparison.Ordinal)) continue;
                return owner.FullName + "." + method.Name;
            }
            return "unknown";
        }
    }
}
