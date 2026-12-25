using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Cega.SoloAdmin
{
    internal static class ShlyopokBridge
    {
        private static Type catType;
        private static MethodInfo mark;

        internal static bool Available
        {
            get
            {
                if (!Chainloader.PluginInfos.ContainsKey("cega.company.shlyopok")) return false;
                if (catType == null) catType = AccessTools.TypeByName("NeedyCats.NeedyCatProp");
                if (mark == null)
                {
                    Type plugin = AccessTools.TypeByName("Cega.Shlyopok.ShlyopokPlugin");
                    if (plugin != null) mark = AccessTools.Method(plugin, "MarkForSpawn");
                }
                return catType != null && mark != null;
            }
        }

        internal static bool IsBase(Item item)
        {
            return Available && item != null && item.spawnPrefab != null && item.spawnPrefab.GetComponent(catType) != null;
        }

        internal static bool Mark(GameObject instance)
        {
            return Available && (bool)mark.Invoke(null, new object[] { instance });
        }
    }

    internal sealed class SpawnCatalog
    {
        internal readonly List<Item> Items = new List<Item>();
        internal readonly List<EnemyType> Enemies = new List<EnemyType>();
        internal Item ShlyopokBase;

        private static bool Registered(GameObject prefab)
        {
            NetworkManager net = NetworkManager.Singleton;
            return prefab != null && net != null && net.NetworkConfig != null && net.NetworkConfig.Prefabs != null &&
                net.NetworkConfig.Prefabs.Contains(prefab) && prefab.GetComponentInChildren<NetworkObject>() != null;
        }

        internal static bool Valid(Item item)
        {
            return item != null && item.isScrap && !String.IsNullOrEmpty(item.itemName) &&
                Registered(item.spawnPrefab) && item.spawnPrefab.GetComponent<GrabbableObject>() != null;
        }

        internal static bool Valid(EnemyType enemy)
        {
            return enemy != null && !enemy.requireNestObjectsToSpawn && !String.IsNullOrEmpty(enemy.enemyName) &&
                Registered(enemy.enemyPrefab) && enemy.enemyPrefab.GetComponent<EnemyAI>() != null;
        }

        internal void Refresh()
        {
            Items.Clear();
            Enemies.Clear();
            ShlyopokBase = null;
            if (!SoloAuthority.Allowed) return;
            StartOfRound round = StartOfRound.Instance;
            if (round != null && round.allItemsList != null && round.allItemsList.itemsList != null)
                foreach (Item item in round.allItemsList.itemsList)
                    if (Valid(item) && !Items.Contains(item))
                    {
                        Items.Add(item);
                        if (ShlyopokBase == null && ShlyopokBridge.IsBase(item)) ShlyopokBase = item;
                    }
            foreach (EnemyType enemy in Resources.FindObjectsOfTypeAll<EnemyType>())
                if (Valid(enemy) && !Enemies.Contains(enemy)) Enemies.Add(enemy);
            Items.Sort(delegate(Item a, Item b) { return StringComparer.OrdinalIgnoreCase.Compare(a.itemName, b.itemName); });
            Enemies.Sort(delegate(EnemyType a, EnemyType b) { return StringComparer.OrdinalIgnoreCase.Compare(a.enemyName, b.enemyName); });
        }
    }

    internal struct SpawnTarget
    {
        internal bool Valid;
        internal Vector3 Position;
        internal float Distance;

        internal static SpawnTarget Capture()
        {
            SpawnTarget result = new SpawnTarget();
            PlayerControllerB player = SoloAuthority.LocalPlayer;
            if (!SoloAuthority.Allowed || player == null || player.gameplayCamera == null) return result;
            Transform camera = player.gameplayCamera.transform;
            RaycastHit[] hits = Physics.RaycastAll(camera.position, camera.forward, 40f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = Single.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(player.transform) || hit.distance >= nearest)
                    continue;
                nearest = hit.distance;
                result.Valid = hit.normal.y >= .45f;
                result.Position = hit.point + hit.normal * .15f;
                result.Distance = hit.distance;
            }
            return result;
        }
    }

    internal static class SoloSpawning
    {
        private static string Result(string action, string reason, string message)
        {
            SoloTelemetry.Result("SpawnResult", "finished", action, reason);
            return message;
        }

        private static bool Ready(SpawnTarget target)
        {
            return SoloAuthority.Allowed && target.Valid && RoundManager.Instance != null &&
                StartOfRound.Instance != null && !StartOfRound.Instance.shipIsLeaving &&
                (StartOfRound.Instance.shipHasLanded || StartOfRound.Instance.inShipPhase);
        }

        internal static string Spawn(Item item, SpawnTarget target, bool shlyopok = false)
        {
            if (!Ready(target) || !SpawnCatalog.Valid(item) || (shlyopok && !ShlyopokBridge.IsBase(item)))
                return Result("loot", "unavailable", "Нет подходящей точки или предмета.");
            GameObject instance = null;
            NetworkObject networkObject = null;
            try
            {
                RoundManager round = RoundManager.Instance;
                instance = UnityEngine.Object.Instantiate(item.spawnPrefab, target.Position, Quaternion.identity, round.spawnedScrapContainer);
                GrabbableObject grabbable = instance.GetComponent<GrabbableObject>();
                networkObject = instance.GetComponentInChildren<NetworkObject>();
                if (shlyopok && !ShlyopokBridge.Mark(instance))
                    throw new InvalidOperationException("Shlyopok integration is unavailable");
                int min = Math.Max(0, item.minValue);
                int max = Math.Max(min, item.maxValue);
                int value = Mathf.Max(0, (int)(UnityEngine.Random.Range(min, max) * round.scrapValueMultiplier));
                // The game's batch scrap RPC also resets the round's total and collected values.
                // Solo mode has no remote recipients, so update the item and its scan node directly.
                grabbable.scrapValue = value;
                if (grabbable.GetComponentInChildren<ScanNodeProperties>() != null) grabbable.SetScrapValue(value);
                grabbable.isInFactory = SoloAuthority.LocalPlayer.isInsideFactory;
                networkObject.Spawn(false);
                return Result("loot", "created", shlyopok ? "Создан Шлёпок (" + value + ")." : "Создано: " + item.itemName + " (" + value + ").");
            }
            catch (Exception ex)
            {
                // A successfully spawned object must not be destroyed locally.
                if (instance != null && (networkObject == null || !networkObject.IsSpawned))
                    UnityEngine.Object.Destroy(instance);
                SoloAdminPlugin.Log.LogWarning("Loot spawn failed: " + ex.GetType().Name + ": " + ex.Message);
                string message = networkObject != null && networkObject.IsSpawned
                    ? "Предмет создан, но произошла ошибка. См. LogOutput.log."
                    : "Не удалось создать предмет. См. LogOutput.log.";
                return Result("loot", "exception", message);
            }
        }

        internal static string Spawn(EnemyType enemy, SpawnTarget target)
        {
            if (!Ready(target) || !SpawnCatalog.Valid(enemy))
                return Result("enemy", "unavailable", "Нет подходящей точки или моба.");
            NavMeshHit nav;
            if (!NavMesh.SamplePosition(target.Position, out nav, 1.5f, NavMesh.AllAreas))
                return Result("enemy", "no_navmesh", "Для моба нужна точка на NavMesh.");
            try
            {
                NetworkObjectReference reference = RoundManager.Instance.SpawnEnemyGameObject(nav.position, 0f, 0, enemy);
                NetworkObject obj;
                if (!reference.TryGet(out obj, NetworkManager.Singleton) || obj == null)
                    return Result("enemy", "missing_reference", "Игра не вернула созданного моба. См. LogOutput.log.");
                EnemyAI ai = obj.GetComponent<EnemyAI>();
                if (ai != null) ai.SetEnemyOutside(enemy.isOutsideEnemy || enemy.isDaytimeEnemy);
                return Result("enemy", "created", "Создано: " + enemy.enemyName + ".");
            }
            catch (Exception ex)
            {
                SoloAdminPlugin.Log.LogWarning("Enemy spawn failed: " + ex.GetType().Name + ": " + ex.Message);
                return Result("enemy", "exception", "Ошибка создания моба. Проверьте LogOutput.log.");
            }
        }
    }
}
