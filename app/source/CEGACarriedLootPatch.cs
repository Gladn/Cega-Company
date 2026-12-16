using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    internal static class CarriedLootPatch
    {
        private const float GiveUpAfterSeconds = 15f;
        private const string CarryChannel = "CEGA.Carry.v1";
        private static CustomMessagingManager carryHandler;
        private static ManualLogSource log;
        private static readonly List<ulong> seenCarry = new List<ulong>();
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, Carry> carried = new ConditionalWeakTable<MaskedPlayerEnemy, Carry>();

        private sealed class Carry
        {
            public bool Decided;
            public bool Skip;
            public bool Posed;
            public float NextPose;
            public float NextSearch;
            public float GiveUpAt;
            public GameObject Visual;
            public Item Item;
            public bool Dropped;
            public bool RemovalSent;
            public bool Failed;
            public bool Priced;
            public bool PriceFailed;
            public bool Fell;
            public bool Synced;
            public bool Unsupported;
            public int Tries;
            public NetworkObject Spawned;
            public int ShownValue;
            public int DroppedValue;
            public int SyncGeneration;
            public string Noted;
        }

        static void NoteVisual(MaskedPlayerEnemy enemy, Carry carry, string reason)
        {
            if (carry.Noted == reason) return;
            carry.Noted = reason;
            if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
            log.LogInfo("CEGA outcome: Carry.VisualRejected op=carry-" + enemy.NetworkObjectId.ToString() + " stage=failed reason=" + reason + " attempts=" + carry.Tries.ToString());
        }

        internal static void Install(Harmony harmony)
        {
            MethodInfo update = AccessTools.Method(typeof(MaskedPlayerEnemy), "Update");
            MethodInfo kill = AccessTools.Method(typeof(MaskedPlayerEnemy), "KillEnemy");
            if (update == null || kill == null) throw new MissingMethodException("MaskedPlayerEnemy carry hooks were not found.");
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(CarriedLootPatch), "GiveLoot"));
            harmony.Patch(kill, postfix: new HarmonyMethod(typeof(CarriedLootPatch), "DropLoot"));
        }

        private static void GiveLoot(MaskedPlayerEnemy __instance)
        {
            if (__instance == null) return;
            Carry carry = carried.GetValue(__instance, delegate(MaskedPlayerEnemy key) { return new Carry(); });
            if (__instance.isEnemyDead)
            {
                DropLoot(__instance);
                return;
            }
            Pose(__instance, carry);
            EnsureCarryHandler();
            if (!__instance.IsServer)
            {
                ApplyShared(__instance, carry);
                return;
            }
            if (carry.Skip || carry.Visual != null || __instance.isEnemyDead) return;
            StartOfRound round = StartOfRound.Instance;
            if (round == null) return;
            if (carry.GiveUpAt <= 0f) carry.GiveUpAt = Time.time + GiveUpAfterSeconds;
            if (!carry.Decided)
            {
                carry.Decided = true;
                if (!CarriedLoot.Carry(round.randomMapSeed, (int)__instance.NetworkObjectId, MimicBalance.CarryChancePercent))
                {
                    carry.Skip = true;
                    return;
                }
            }
            if (Time.time > carry.GiveUpAt)
            {
                carry.Skip = true;
                return;
            }
            if (Time.time < carry.NextSearch) return;
            carry.NextSearch = Time.time + 0.5f;
            Transform holder = FindHolder(__instance.transform);
            Item item = holder == null ? null : Pick(round, __instance);
            if (holder == null || item == null || item.spawnPrefab == null) return;
            GameObject visual = BuildVisual(item.spawnPrefab, holder);
            if (visual == null) return;
            carry.Visual = visual;
            carry.Item = item;
            carry.ShownValue = CarriedLoot.DisplayValue(item.minValue, item.maxValue, round.randomMapSeed, (int)__instance.NetworkObjectId);
            carry.DroppedValue = CarriedLoot.DropValue(item.minValue);
            if (__instance.creatureAnimator != null) __instance.creatureAnimator.SetTrigger("HoldOneItem");
            carry.Posed = true;
            SendCarry(__instance.NetworkObjectId, IndexOf(round, item), false);
        }

        static void ApplyShared(MaskedPlayerEnemy enemy, Carry carry)
        {
            if (enemy.NetworkObjectId == 0UL) { NoteVisual(enemy, carry, "network_unassigned"); return; }
            if (!seenCarry.Contains(enemy.NetworkObjectId))
            {
                if (carry.Visual != null) UnityEngine.Object.Destroy(carry.Visual);
                carry.Visual = null;
                carry.Posed = false;
                carry.Unsupported = false;
                carry.Tries = 0;
                return;
            }
            if (carry.Visual != null || carry.Unsupported) return;
            if (Time.time < carry.NextSearch) return;
            carry.NextSearch = Time.time + 0.5f;
            StartOfRound round = StartOfRound.Instance;
            int index = IndexFor(enemy.NetworkObjectId);
            if (enemy.NetworkObjectId == 0UL) { NoteVisual(enemy, carry, "network_unassigned"); return; }
            if (round == null || round.allItemsList == null || index < 0 || index >= round.allItemsList.itemsList.Count) { NoteVisual(enemy, carry, "catalog_missing"); return; }
            Item item = round.allItemsList.itemsList[index];
            if (item == null) { NoteVisual(enemy, carry, "catalog_missing"); return; }
            if (item.spawnPrefab == null) { NoteVisual(enemy, carry, "resource_missing"); return; }
            Transform holder = FindHolder(enemy.transform);
            if (holder == null) { NoteVisual(enemy, carry, "holder_missing"); return; }
            carry.Visual = BuildVisual(item.spawnPrefab, holder);
            if (carry.Visual == null)
            {
                carry.Tries++;
                if (carry.Tries >= 8)
                {
                    carry.Unsupported = true;
                    NoteVisual(enemy, carry, "build_failed");
                }
                return;
            }
            if (enemy.creatureAnimator != null)
            {
                enemy.creatureAnimator.SetTrigger("HoldOneItem");
                carry.Posed = true;
            }
        }

        private static void DropLoot(MaskedPlayerEnemy __instance)
        {
            Carry carry;
            if (__instance == null || !__instance.isEnemyDead || !carried.TryGetValue(__instance, out carry)) return;
            Vector3 spot = carry.Visual != null ? carry.Visual.transform.position : __instance.transform.position;
            if (carry.Visual != null) UnityEngine.Object.Destroy(carry.Visual);
            carry.Visual = null;
            if (!__instance.IsServer || carry.Failed || carry.Item == null || carry.Item.spawnPrefab == null) return;
            if (!carry.RemovalSent)
            {
                SendCarry(__instance.NetworkObjectId, 0, true);
                carry.RemovalSent = true;
            }
            if (!carry.Dropped)
            {
            GameObject created = UnityEngine.Object.Instantiate(carry.Item.spawnPrefab, spot, Quaternion.identity);
            GrabbableObject loot = created.GetComponent<GrabbableObject>();
            NetworkObject net = created.GetComponent<NetworkObject>();
            if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
            if (loot == null || net == null)
            {
                UnityEngine.Object.Destroy(created);
                carry.Failed = true;
                log.LogInfo("CEGA outcome: Carry.DropResult op=carry-" + __instance.NetworkObjectId.ToString() + " stage=failed reason=invalid_prefab");
                return;
            }
            try { net.Spawn(true); }
            catch (Exception)
            {
                UnityEngine.Object.Destroy(created);
                carry.Failed = true;
                log.LogInfo("CEGA outcome: Carry.DropResult op=carry-" + __instance.NetworkObjectId.ToString() + " stage=failed reason=spawn_failed");
                return;
            }
            carry.Dropped = true;
            log.LogInfo("CEGA outcome: Carry.DropResult op=carry-" + __instance.NetworkObjectId.ToString() + " stage=spawned price=" + carry.DroppedValue.ToString());
            carry.Spawned = net;
            }
            if (carry.Spawned == null) return;
            GrabbableObject droppedLoot = carry.Spawned.GetComponent<GrabbableObject>();
            if (droppedLoot == null)
            {
                if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
                log.LogInfo("CEGA outcome: Carry.PriceResult op=carry-" + __instance.NetworkObjectId.ToString() + " stage=failed reason=price_unreadable");
                return;
            }
            if (!carry.Priced && !carry.PriceFailed) droppedLoot.SetScrapValue(carry.DroppedValue);
            int actualPrice = droppedLoot.scrapValue;
            CarriedLoot.DropStep step = CarriedLoot.Advance(true, carry.Priced, carry.PriceFailed, carry.Fell, carry.Synced, carry.DroppedValue, actualPrice);
            if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
            if (step.PriceFailed)
            {
                carry.PriceFailed = true;
                log.LogInfo("CEGA outcome: Carry.PriceResult op=carry-" + __instance.NetworkObjectId.ToString() + " stage=failed reason=price_mismatch price=" + actualPrice.ToString());
            }
            else if (step.DoPrice)
            {
                carry.Priced = true;
                log.LogInfo("CEGA outcome: Carry.PriceResult op=carry-" + __instance.NetworkObjectId.ToString() + " stage=applied price=" + carry.DroppedValue.ToString());
            }
            if (step.DoFall)
            {
                droppedLoot.startFallingPosition = spot;
                droppedLoot.FallToGround(false, false, spot);
                carry.Fell = true;
                log.LogInfo("CEGA outcome: Carry.DropResult op=carry-" + __instance.NetworkObjectId.ToString() + " stage=fell price=" + carry.DroppedValue.ToString());
            }
            if (step.DoSync && RoundManager.Instance != null)
            {
                RoundManager.Instance.SyncScrapValuesClientRpc(new[] { new NetworkObjectReference(carry.Spawned) }, new[] { carry.DroppedValue });
                carry.Synced = true;
            }
        }

        private static void Pose(MaskedPlayerEnemy enemy, Carry carry)
        {
            if (carry.Posed || enemy.creatureAnimator == null || Time.time < carry.NextPose) return;
            carry.NextPose = Time.time + 0.5f;
            if (carry.Visual == null) return;
            enemy.creatureAnimator.SetTrigger("HoldOneItem");
            carry.Posed = true;
        }

        private static Transform FindHolder(Transform root)
        {
            Transform hand = null;
            Transform[] bones = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < bones.Length; i++)
            {
                Transform bone = bones[i];
                if (bone.name == "LocalItemHolder") return bone;
                if (hand == null && (bone.name == "hand.R" || bone.name == "Hand.R")) hand = bone;
            }
            return hand;
        }

        private static Item Pick(StartOfRound round, MaskedPlayerEnemy enemy)
        {
            if (round.allItemsList == null || round.allItemsList.itemsList == null) return null;
            List<Item> eligible = new List<Item>();
            for (int i = 0; i < round.allItemsList.itemsList.Count; i++)
            {
                Item item = round.allItemsList.itemsList[i];
                if (item == null || item.spawnPrefab == null) continue;
                if (CarriedLoot.Eligible(item.isScrap, item.twoHanded, item.twoHandedAnimation, item.itemName)) eligible.Add(item);
            }
            int index = CarriedLoot.Choose(round.randomMapSeed, (int)enemy.NetworkObjectId, eligible.Count);
            if (index < 0) return null;
            return eligible[index];
        }

        static GameObject BuildVisual(GameObject prefab, Transform holder)
        {
            GameObject created = new GameObject("CEGA carried loot visual");
            created.SetActive(false);
            created.transform.SetParent(holder, false);
            created.transform.localScale = prefab.transform.localScale;
            if (!CopyVisualMeshes(prefab.transform, created.transform))
            {
                UnityEngine.Object.Destroy(created);
                return null;
            }
            created.SetActive(true);
            return created;
        }

        static bool CopyVisualMeshes(Transform source, Transform destination)
        {
            bool visible = false;
            MeshFilter mesh = source.GetComponent<MeshFilter>();
            MeshRenderer renderer = source.GetComponent<MeshRenderer>();
            if (mesh != null && mesh.sharedMesh != null && renderer != null && renderer.enabled)
            {
                destination.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                destination.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                visible = true;
            }
            for (int i = 0; i < source.childCount; i++)
            {
                Transform child = source.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                GameObject copy = new GameObject("Mesh");
                copy.transform.SetParent(destination, false);
                copy.transform.localPosition = child.localPosition;
                copy.transform.localRotation = child.localRotation;
                copy.transform.localScale = child.localScale;
                if (CopyVisualMeshes(child, copy.transform)) visible = true;
                else UnityEngine.Object.Destroy(copy);
            }
            return visible;
        }

        static int IndexOf(StartOfRound round, Item item)
        {
            for (int i = 0; i < round.allItemsList.itemsList.Count; i++) if (round.allItemsList.itemsList[i] == item) return i;
            return -1;
        }

        static readonly Dictionary<ulong, int> sharedIndex = new Dictionary<ulong, int>();
        static readonly List<ulong> tombs = new List<ulong>();

        static int IndexFor(ulong id)
        {
            int index;
            return sharedIndex.TryGetValue(id, out index) ? index : -1;
        }

        static void EnsureCarryHandler()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager.CustomMessagingManager == null) return;
            if (carryHandler == manager.CustomMessagingManager) return;
            if (carryHandler != null)
            {
                try { carryHandler.UnregisterNamedMessageHandler(CarryChannel); }
                catch (Exception) { }
            }
            manager.CustomMessagingManager.RegisterNamedMessageHandler(CarryChannel, OnCarry);
            carryHandler = manager.CustomMessagingManager;
        }

        static void SendCarry(ulong enemyId, int itemIndex, bool drop)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || manager.CustomMessagingManager == null || itemIndex < 0) return;
            byte[] packet = new byte[16];
            packet[0] = (byte)(enemyId & 255);
            packet[1] = (byte)((enemyId >> 8) & 255);
            packet[2] = (byte)((enemyId >> 16) & 255);
            packet[3] = (byte)((enemyId >> 24) & 255);
            packet[4] = (byte)((enemyId >> 32) & 255);
            packet[5] = (byte)((enemyId >> 40) & 255);
            packet[6] = (byte)((enemyId >> 48) & 255);
            packet[7] = (byte)((enemyId >> 56) & 255);
            packet[8] = (byte)(itemIndex & 255);
            packet[9] = (byte)((itemIndex >> 8) & 255);
            packet[10] = (byte)((itemIndex >> 16) & 255);
            packet[11] = (byte)((itemIndex >> 24) & 255);
            packet[12] = drop ? (byte)1 : (byte)0;
            packet[13] = (byte)'C';
            packet[14] = (byte)'L';
            packet[15] = 1;
            foreach (ulong clientId in manager.ConnectedClientsIds)
            {
                if (clientId == manager.LocalClientId) continue;
                FastBufferWriter writer = new FastBufferWriter(packet.Length, Unity.Collections.Allocator.Temp, packet.Length);
                try
                {
                    writer.WriteBytesSafe(packet, packet.Length, 0);
                    manager.CustomMessagingManager.SendNamedMessage(CarryChannel, clientId, writer, NetworkDelivery.Reliable);
                }
                finally { writer.Dispose(); }
            }
        }

        static void OnCarry(ulong sender, FastBufferReader reader)
        {
            if (NetworkManager.Singleton == null || sender != NetworkManager.ServerClientId) return;
            if (reader.Length - reader.Position != 16) return;
            byte[] packet = new byte[16];
            reader.ReadBytesSafe(ref packet, 16, 0);
            if (packet[13] != (byte)'C' || packet[14] != (byte)'L' || packet[15] != 1) return;
            ulong id = (ulong)packet[0] | ((ulong)packet[1] << 8) | ((ulong)packet[2] << 16) | ((ulong)packet[3] << 24) | ((ulong)packet[4] << 32) | ((ulong)packet[5] << 40) | ((ulong)packet[6] << 48) | ((ulong)packet[7] << 56);
            int index = packet[8] | (packet[9] << 8) | (packet[10] << 16) | (packet[11] << 24);
            if (packet[12] == 1)
            {
                sharedIndex.Remove(id);
                seenCarry.Remove(id);
                if (!tombs.Contains(id)) tombs.Add(id);
                if (tombs.Count > 32) tombs.RemoveAt(0);
                return;
            }
            if (tombs.Contains(id)) return;
            sharedIndex[id] = index;
            if (!seenCarry.Contains(id)) seenCarry.Add(id);
        }

        private static void Hold(GrabbableObject loot, bool dropped)
        {
            loot.EnablePhysics(dropped);
            loot.grabbable = dropped;
            loot.grabbableToEnemies = dropped;
            loot.isHeldByEnemy = !dropped;
            if (loot.radarIcon != null) loot.radarIcon.gameObject.SetActive(dropped);
            MonoBehaviour[] behaviours = loot.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour != null && behaviour.GetType().Name == "ScanNodeProperties") behaviour.enabled = dropped;
            }
        }

        private static IEnumerator SyncValue(NetworkObject net, Carry carry, int generation)
        {
            yield return new WaitForSeconds(0.25f);
            if (carry == null || carry.SyncGeneration != generation) yield break;
            if (net == null || !net.IsSpawned || RoundManager.Instance == null || !RoundManager.Instance.IsServer) yield break;
            GrabbableObject loot = net.GetComponent<GrabbableObject>();
            if (loot == null) yield break;
            int value = CarriedLoot.DelayedScrapValue(generation, carry.SyncGeneration, loot.scrapValue);
            if (value < 0) yield break;
            RoundManager.Instance.SyncScrapValuesClientRpc(new[] { new NetworkObjectReference(net) }, new[] { value });
        }
    }
}
