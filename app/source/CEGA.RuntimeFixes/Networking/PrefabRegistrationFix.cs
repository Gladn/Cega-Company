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
        private static readonly Dictionary<uint, List<NetworkPrefab>> cohorts = new Dictionary<uint, List<NetworkPrefab>>();
        private static bool lastRestoreFailed;
        private static int registrationSequence;
        private static int zeroHashEntries;
        private static int conflictEntries;
        private static int zeroRetargeted, zeroRejected, pairRetargeted, pairRejected;
        private static string lastMapKey;
        private static int seenManager;
        private static readonly FieldInfo objectHash = typeof(NetworkObject).GetField("GlobalObjectIdHash",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            reported.Clear();
            poisonedHashes.Clear();
            cohorts.Clear();
            lastRestoreFailed = false;
            registrationSequence = 0;
            zeroHashEntries = 0;
            conflictEntries = 0;
            zeroRetargeted = zeroRejected = pairRetargeted = pairRejected = 0;
            lastMapKey = null;
            PatchTarget.Apply(harmony, typeof(PrefabRegistrationFix),
                PatchTarget.RequireMethod(typeof(NetworkPrefabs), "AddPrefabRegistration"), "SkipIdenticalPrefab");
            MethodInfo lobby = AccessTools.DeclaredMethod(typeof(StartOfRound), "Start");
            if (lobby != null)
                harmony.Patch(lobby, postfix: new HarmonyMethod(typeof(PrefabRegistrationFix), "LogLobbyNetworkMap"));
            MethodInfo ended = AccessTools.DeclaredMethod(typeof(StartOfRound), "OnDestroy");
            if (ended != null)
                harmony.Patch(ended, postfix: new HarmonyMethod(typeof(PrefabRegistrationFix), "ResetSession"));
            MethodInfo generateLevel = AccessTools.DeclaredMethod(typeof(RoundManager), "GenerateNewLevelClientRpc",
                new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(int[]) });
            if (generateLevel != null)
                harmony.Patch(generateLevel, postfix: new HarmonyMethod(typeof(PrefabRegistrationFix), "LogLevelNetworkMap"));
        }

        private static void NoteLobby()
        {
            NetworkManager manager = NetworkManager.Singleton;
            int id = manager == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(manager);
            if (id == 0) id = 1;
            if (id == seenManager) return;
            seenManager = id;
            poisonedHashes.Clear();
            cohorts.Clear();
            lastMapKey = null;
        }

        private static void ResetSession()
        {
            seenManager = 0;
            poisonedHashes.Clear();
            cohorts.Clear();
            lastMapKey = null;
        }

        private static bool SkipIdenticalPrefab(NetworkPrefabs __instance, NetworkPrefab __0, ref bool __result)
        {
            NoteLobby();
            registrationSequence++;
            if (__0 == null || __0.Prefab == null || __0.Override != NetworkPrefabOverride.None) return true;
            uint hash;
            try { hash = __0.SourcePrefabGlobalObjectIdHash; }
            catch (InvalidOperationException) { return true; } // let Validate report malformed entries

            bool listening = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            if (hash == 0 && !listening)
            {
                zeroHashEntries++;
                uint stable = FreeHash(__instance, __0, StableHash(__0.Prefab));
                if (stable == 0 || !AssignHash(__0, stable))
                {
                    zeroRejected++;
                    if (reported.Add("unchanged:" + __0.Prefab.name) && log != null)
                        log.LogWarning("Could not retarget network hash for " + __0.Prefab.name + "; left unchanged so registration is not split.");
                    return true;
                }
                hash = stable;
                zeroRetargeted++;
                if (reported.Add("stable:" + __0.Prefab.name + ":" + stable) && log != null)
                    log.LogWarning("Assigned stable network hash " + stable + " to " + __0.Prefab.name +
                        " | scene=" + ResolveSceneName(__0.Prefab) + " | caller=" + ResolveCaller() +
                        " | components=[" + DescribePrefab(__0.Prefab) + "].");
            }

            NetworkPrefab existing;
            bool collided = __instance.NetworkPrefabOverrideLinks.TryGetValue(hash, out existing);
            if (!collided && !poisonedHashes.Contains(hash)) return true;

            if (existing != null && hash != 0 && existing.Override == NetworkPrefabOverride.None && existing.Prefab == __0.Prefab)
            {
                // The original rejects this duplicate too. Avoid the redundant
                // registration, without modifying hashes or admitting conflicts.
                __result = false;
                if (reported.Add("duplicate:" + hash) && log != null)
                    log.LogInfo("Skipped repeated registration of the same prefab: " + __0.Prefab.name + " (" + hash + ")");
                return false;
            }

            string existingName = existing == null || existing.Prefab == null ? "<null>" : existing.Prefab.name;
            string incomingName = __0.Prefab.name;
            string existingSig = existing == null ? "" : Identity(existing.Prefab);
            string incomingSig = Identity(__0.Prefab);
            bool sameStructure = existing != null && existing.Prefab != null && string.Equals(existingSig, incomingSig, StringComparison.Ordinal)
                && string.Equals(existingName, incomingName, StringComparison.Ordinal);
            bool retargeted = false;
            if (!sameStructure && !listening && (existing == null || existing.Override == NetworkPrefabOverride.None))
            {
                poisonedHashes.Add(hash);
                conflictEntries++;
                retargeted = ApplyCohort(__instance, hash, existing, __0);
                if (retargeted) pairRetargeted++;
                else pairRejected++;
                if (!retargeted && log != null)
                    log.LogWarning(lastRestoreFailed
                        ? "Critical: network hash restore failed for " + existingName + " / " + incomingName + " (" + hash + ")."
                        : "Could not retarget colliding hash " + hash + " for " + existingName + " / " + incomingName + "; left unchanged.");
            }
            if (reported.Add("collision:" + hash + ":" + existingName + ":" + incomingName) && log != null)
            {
                int registeredCount = __instance.Prefabs != null ? __instance.Prefabs.Count : __instance.NetworkPrefabOverrideLinks.Count;
                string message = "Different prefabs share network hash " + hash + " at seq #" + registrationSequence +
                    " (registeredCount=" + registeredCount + ", existingIndex=" + IndexOfPrefab(__instance, existing) + "): " +
                    existingName + " / " + incomingName +
                    " | structure=" + (sameStructure ? "identical-copy" : "DIFFERENT") +
                    " | scene=" + ResolveSceneName(__0.Prefab) + " | caller=" + ResolveCaller() +
                    " | existing=[" + DescribePrefab(existing == null ? null : existing.Prefab) + "] | incoming=[" + DescribePrefab(__0.Prefab) + "]" +
                    ". " + (sameStructure ? "Duplicate prefab left for the original check." : (retargeted ? "The collision set received stable hashes." : (lastRestoreFailed ? "Critical: rollback failed and the map was not rewritten onto a hash the prefab does not have." : "Hashes were left unchanged.")));
                if (retargeted) log.LogInfo(message);
                else log.LogError(message);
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
            int activeZeros = 0, activeDuplicates = 0;
            var hashes = new HashSet<uint>();
            if (list != null) foreach (NetworkPrefab prefab in list)
            {
                if (prefab == null || prefab.Prefab == null) continue;
                uint hash = ReadHash(prefab);
                if (hash == 0) activeZeros++;
                else if (!hashes.Add(hash)) activeDuplicates++;
            }
            string planetLabel = string.IsNullOrEmpty(planet) ? "unknown" : planet;
            string phaseLabel = string.IsNullOrEmpty(phase) ? "unknown" : phase;
            return "NetworkPrefab map snapshot: phase=" + phaseLabel +
                " | role=" + (isServer ? "host" : "client") +
                " | seed=" + seed + " | level=" + levelId + " (" + planetLabel + ")" +
                " | scene=" + (string.IsNullOrEmpty(scene) ? "<none>" : scene) +
                " | prefabs=" + count + " | mapHash=" + mapHash.ToString("X16") +
                " | canonicalHash=" + canonical.ToString("X16") +
                " | zeroHashes=" + zeroHashEntries + " | collisions=" + conflictEntries +
                " | zerosFixed=" + zeroRetargeted + " | zerosFailed=" + zeroRejected +
                " | pairsFixed=" + pairRetargeted + " | pairsFailed=" + pairRejected +
                " | activeZeros=" + activeZeros + " | activeDuplicates=" + activeDuplicates;
        }

        internal static string CaptureForDiagnostics(StartOfRound round, string phase)
        {
            if (log == null || round == null) return null;
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || manager.NetworkConfig == null) return null;
            ulong hash;
            string planet = round.currentLevel == null ? null : round.currentLevel.PlanetName;
            return BuildNetworkMapSummary(manager.NetworkConfig.Prefabs, round.randomMapSeed, round.currentLevelID,
                manager.IsServer, planet, ResolveSceneName(round.gameObject), phase, out hash);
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
            if (entry == null || entry.Prefab == null || entry.Override != NetworkPrefabOverride.None || hash == 0) return false;
            if (ReadHash(entry) == hash) return true;
            try
            {
                PropertyInfo property = entry.GetType().GetProperty("SourcePrefabGlobalObjectIdHash");
                if (property != null && property.CanWrite) property.SetValue(entry, hash, null);
                else
                {
                    // NGO v81 derives the read-only getter from the root NetworkObject.
                    NetworkObject root = entry.Prefab.GetComponent<NetworkObject>();
                    if (root == null || root.IsSpawned || objectHash == null || objectHash.FieldType != typeof(uint)) return false;
                    uint previous = (uint)objectHash.GetValue(root);
                    if (previous != ReadHash(entry)) return false;
                    objectHash.SetValue(root, hash);
                    if (ReadHash(entry) == hash) return true;
                    objectHash.SetValue(root, previous);
                    return false;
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

        static bool ApplyCohort(NetworkPrefabs list, uint shared, NetworkPrefab existing, NetworkPrefab incoming)
        {
            lastRestoreFailed = false;
            if (list == null || incoming == null || incoming.Prefab == null) return false;
            List<NetworkPrefab> group;
            if (!cohorts.TryGetValue(shared, out group))
            {
                group = new List<NetworkPrefab>();
                cohorts[shared] = group;
            }
            // A manager can rebuild its registry without being destroyed. Do not
            // reinsert stale prefabs from a previous pass or a failed registration.
            for (int i = group.Count - 1; i >= 0; i--)
            {
                uint key;
                if (!FindKey(list, group[i], out key)) group.RemoveAt(i);
            }
            AddMember(group, existing);
            AddMember(group, incoming);
            if (group.Count == 0) return false;

            var previousHash = new uint[group.Count];
            var previousKey = new uint[group.Count];
            var hadKey = new bool[group.Count];
            for (int i = 0; i < group.Count; i++)
            {
                previousHash[i] = ReadHash(group[i]);
                uint key;
                hadKey[i] = FindKey(list, group[i], out key);
                previousKey[i] = key;
            }

            var blocked = new HashSet<uint>();
            foreach (KeyValuePair<uint, NetworkPrefab> pair in list.NetworkPrefabOverrideLinks)
            {
                if (pair.Value == null || ContainsMember(group, pair.Value)) continue;
                blocked.Add(pair.Key);
            }

            var order = new List<NetworkPrefab>(group);
            order.Sort(delegate(NetworkPrefab left, NetworkPrefab right)
            {
                return string.CompareOrdinal(PlanKey(left), PlanKey(right));
            });
            var assigned = new uint[order.Count];
            for (int i = 0; i < order.Count; i++)
            {
                if (order[i] == null || order[i].Prefab == null) return false;
                uint reserved = Reserve(blocked, StableHash(order[i].Prefab));
                if (reserved == 0)
                {
                    lastRestoreFailed = !RestoreGroup(list, group, previousHash, previousKey, hadKey);
                    return false;
                }
                assigned[i] = reserved;
                blocked.Add(reserved);
            }

            var clearing = new List<uint>();
            foreach (KeyValuePair<uint, NetworkPrefab> pair in list.NetworkPrefabOverrideLinks)
            {
                if (ContainsMember(group, pair.Value)) clearing.Add(pair.Key);
            }
            for (int i = 0; i < clearing.Count; i++) list.NetworkPrefabOverrideLinks.Remove(clearing[i]);
            for (int i = 0; i < order.Count; i++)
            {
                if (!AssignHash(order[i], assigned[i]) || ReadHash(order[i]) != assigned[i])
                {
                    lastRestoreFailed = !RestoreGroup(list, group, previousHash, previousKey, hadKey);
                    return false;
                }
            }
            for (int i = 0; i < order.Count; i++)
            {
                // AddPrefabRegistration must validate and insert the incoming entry itself.
                // Pre-inserting it makes NGO reject the prefab as a duplicate.
                if (ReferenceEquals(order[i], incoming)) continue;
                uint hash = assigned[i];
                NetworkPrefab occupied;
                if (list.NetworkPrefabOverrideLinks.TryGetValue(hash, out occupied) && !ReferenceEquals(occupied, order[i]))
                {
                    lastRestoreFailed = !RestoreGroup(list, group, previousHash, previousKey, hadKey);
                    return false;
                }
                list.NetworkPrefabOverrideLinks[hash] = order[i];
            }
            return true;
        }

        static void AddMember(List<NetworkPrefab> group, NetworkPrefab entry)
        {
            if (entry == null || entry.Prefab == null || ContainsMember(group, entry)) return;
            group.Add(entry);
        }

        static bool ContainsMember(List<NetworkPrefab> group, NetworkPrefab entry)
        {
            for (int i = 0; i < group.Count; i++)
                if (ReferenceEquals(group[i], entry)) return true;
            return false;
        }

        static bool FindKey(NetworkPrefabs list, NetworkPrefab entry, out uint key)
        {
            key = 0;
            foreach (KeyValuePair<uint, NetworkPrefab> pair in list.NetworkPrefabOverrideLinks)
            {
                if (!ReferenceEquals(pair.Value, entry)) continue;
                key = pair.Key;
                return true;
            }
            return false;
        }

        static bool RestoreGroup(NetworkPrefabs list, List<NetworkPrefab> group, uint[] previousHash, uint[] previousKey, bool[] hadKey)
        {
            bool all = true;
            var restored = new bool[group.Count];
            for (int i = 0; i < group.Count; i++)
            {
                restored[i] = AssignHash(group[i], previousHash[i]) && ReadHash(group[i]) == previousHash[i];
                if (!restored[i]) all = false;
            }
            var remove = new List<uint>();
            foreach (KeyValuePair<uint, NetworkPrefab> pair in list.NetworkPrefabOverrideLinks)
            {
                if (ContainsMember(group, pair.Value)) remove.Add(pair.Key);
            }
            for (int i = 0; i < remove.Count; i++) list.NetworkPrefabOverrideLinks.Remove(remove[i]);
            for (int i = 0; i < group.Count; i++)
            {
                if (!restored[i] || !hadKey[i]) continue;
                list.NetworkPrefabOverrideLinks[previousKey[i]] = group[i];
            }
            return all;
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
            var sb = new StringBuilder();
            sb.Append("types=");
            AppendTypeCounts(sb, prefab);
            sb.Append("|hier=");
            AppendHierarchy(sb, prefab.transform);
            sb.Append("|net=");
            AppendNetworkOrder(sb, prefab);
            sb.Append("|bundle=").Append(ReadStringMember(prefab, "assetBundle"));
            sb.Append("|package=").Append(ReadStringMember(prefab, "packageId"));
            return sb.ToString();
        }

        static void AppendTypeCounts(StringBuilder sb, GameObject prefab)
        {
            Component[] components = prefab.GetComponentsInChildren<Component>(true);
            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            if (components != null)
            {
                for (int i = 0; i < components.Length; i++)
                {
                    Component c = components[i];
                    if (c == null) continue;
                    string key = TypeKey(c.GetType());
                    int existingCount;
                    counts[key] = counts.TryGetValue(key, out existingCount) ? existingCount + 1 : 1;
                }
            }
            foreach (KeyValuePair<string, int> pair in counts)
            {
                if (sb.Length > 0 && sb[sb.Length - 1] != '=') sb.Append(',');
                sb.Append(pair.Key).Append('*').Append(pair.Value);
            }
        }

        static void AppendHierarchy(StringBuilder sb, Transform node)
        {
            if (node == null || node.childCount <= 0) return;
            MethodInfo getChild = node.GetType().GetMethod("GetChild", new[] { typeof(int) });
            if (getChild == null) return;
            for (int i = 0; i < node.childCount; i++)
            {
                Transform child = getChild.Invoke(node, new object[] { i }) as Transform;
                string childName = child != null && child.gameObject != null ? child.gameObject.name : "";
                sb.Append(i).Append(':').Append(childName).Append('/');
                AppendHierarchy(sb, child);
            }
        }

        static void AppendNetworkOrder(StringBuilder sb, GameObject prefab)
        {
            Component[] components = prefab.GetComponentsInChildren<Component>(true);
            if (components == null) return;
            for (int i = 0; i < components.Length; i++)
            {
                Component c = components[i];
                if (c == null) continue;
                Type type = c.GetType();
                string ns = type.Namespace ?? "";
                if (type.Name != "NetworkObject" && !ns.StartsWith("Unity.Netcode", StringComparison.Ordinal)) continue;
                if (sb.Length > 0 && sb[sb.Length - 1] != '=') sb.Append(';');
                sb.Append(i).Append(':').Append(TypeKey(type));
            }
        }

        static string TypeKey(Type type)
        {
            if (type == null) return "";
            string fullName = string.IsNullOrEmpty(type.FullName) ? type.Name : type.FullName;
            string assembly = type.Assembly != null ? type.Assembly.GetName().Name : "";
            return fullName + "@" + assembly;
        }

        static string ReadStringMember(object target, string name)
        {
            if (target == null || string.IsNullOrEmpty(name)) return "";
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null || field.FieldType != typeof(string)) return "";
            string value = field.GetValue(target) as string;
            return value ?? "";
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
