using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    internal static class CarriedLootPatch
    {
        private const float GiveUpAfterSeconds = 8f;
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, Carry> carried = new ConditionalWeakTable<MaskedPlayerEnemy, Carry>();

        private sealed class Carry
        {
            public bool Decided;
            public bool Skip;
            public bool Posed;
            public float NextPose;
            public float NextSearch;
            public float GiveUpAt;
            public GrabbableObject Loot;
            public int ShownValue;
            public int DroppedValue;
            public int SyncGeneration;
        }

        internal static void Install(Harmony harmony)
        {
            MethodInfo update = AccessTools.Method(typeof(MaskedPlayerEnemy), "Update");
            MethodInfo kill = AccessTools.Method(typeof(MaskedPlayerEnemy), "KillEnemy");
            if (update == null || kill == null) throw new MissingMethodException("MaskedPlayerEnemy carry hooks were not found.");
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(CarriedLootPatch), "GiveLoot"));
            harmony.Patch(kill, prefix: new HarmonyMethod(typeof(CarriedLootPatch), "DropLoot"));
        }

        private static void GiveLoot(MaskedPlayerEnemy __instance)
        {
            if (__instance == null) return;
            Carry carry = carried.GetValue(__instance, delegate(MaskedPlayerEnemy key) { return new Carry(); });
            Pose(__instance, carry);
            if (!__instance.IsServer || carry.Skip || carry.Loot != null || __instance.isEnemyDead) return;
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
            int shown = CarriedLoot.DisplayValue(item.minValue, item.maxValue, round.randomMapSeed, (int)__instance.NetworkObjectId);
            int dropped = CarriedLoot.DropValue(item.minValue);
            GameObject created = UnityEngine.Object.Instantiate(item.spawnPrefab, holder.position, holder.rotation, holder);
            GrabbableObject loot = created.GetComponent<GrabbableObject>();
            NetworkObject net = created.GetComponent<NetworkObject>();
            if (loot == null || net == null)
            {
                UnityEngine.Object.Destroy(created);
                carry.Skip = true;
                return;
            }
            created.transform.localPosition = Vector3.zero;
            created.transform.localRotation = Quaternion.identity;
            Hold(loot, false);
            loot.SetScrapValue(shown);
            bool attached = false;
            try
            {
                net.Spawn(true);
                attached = net.TrySetParent(holder, false);
            }
            catch (Exception)
            {
                attached = false;
            }
            if (!attached)
            {
                try { if (net.IsSpawned) net.Despawn(true); }
                catch (Exception) { }
                UnityEngine.Object.Destroy(created);
                carry.Skip = true;
                return;
            }
            carry.Loot = loot;
            carry.ShownValue = shown;
            carry.DroppedValue = dropped;
            if (__instance.creatureAnimator != null) __instance.creatureAnimator.SetTrigger("HoldOneItem");
            carry.Posed = true;
            carry.SyncGeneration++;
            __instance.StartCoroutine(SyncValue(net, carry, carry.SyncGeneration));
        }

        private static void DropLoot(MaskedPlayerEnemy __instance)
        {
            Carry carry;
            if (__instance == null || !__instance.IsServer || !carried.TryGetValue(__instance, out carry) || carry.Loot == null) return;
            GrabbableObject loot = carry.Loot;
            carry.Loot = null;
            if (loot == null) return;
            NetworkObject net = loot.NetworkObject;
            if (net != null) net.TrySetParent((Transform)null, true);
            loot.transform.SetParent(null, true);
            Hold(loot, true);
            carry.SyncGeneration++;
            loot.SetScrapValue(carry.DroppedValue);
            loot.startFallingPosition = loot.transform.position;
            loot.FallToGround(false, false, loot.transform.position);
            if (net != null && RoundManager.Instance != null)
                RoundManager.Instance.SyncScrapValuesClientRpc(new[] { new NetworkObjectReference(net) }, new[] { carry.DroppedValue });
        }

        private static void Pose(MaskedPlayerEnemy enemy, Carry carry)
        {
            if (carry.Posed || enemy.creatureAnimator == null || Time.time < carry.NextPose) return;
            carry.NextPose = Time.time + 0.5f;
            GrabbableObject[] found = enemy.GetComponentsInChildren<GrabbableObject>();
            if (found == null || found.Length == 0) return;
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
