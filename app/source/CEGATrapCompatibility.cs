using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CEGACompany
{
    internal static class TrapCompatibility
    {
        private static FieldInfo cooldown, pending;
        private static MethodInfo teleport, prime;
        private static ManualLogSource log;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            var trap = AccessTools.TypeByName("LethalThings.MonoBehaviours.TeleporterTrap");
            cooldown = AccessTools.Field(trap, "teleportCooldown");
            pending = AccessTools.Field(trap, "teleportingAI");
            teleport = AccessTools.Method(trap, "TeleportEnemyCoroutine");
            prime = AccessTools.Method(trap, "PlayPrimeServerRpc");
            harmony.Patch(AccessTools.Method(trap, "OnTriggerStay"),
                prefix: new HarmonyMethod(typeof(TrapCompatibility), "TryTeleportEnemy"));
            harmony.Patch(AccessTools.Method(trap, "TeleportEnemy"),
                prefix: new HarmonyMethod(typeof(TrapCompatibility), "CanApplyTeleport"));
            harmony.Patch(AccessTools.Method(trap, "TeleportPlayerServerRpc"),
                prefix: new HarmonyMethod(typeof(TrapCompatibility), "ValidatePlayerDestination"));
        }

        private static bool ValidatePlayerDestination(NetworkBehaviour __instance, int __0, ref Vector3 __1)
        {
            // Validate the request on the server immediately before the trap broadcasts it.
            if (!GameplayFixes.Receiving(__instance)) return true;
            if (!__instance.IsServer || !__instance.IsSpawned) return false;
            var ship = StartOfRound.Instance;
            var round = RoundManager.Instance;
            if (ship == null || ship.inShipPhase || round == null || ship.allPlayerScripts == null ||
                __0 < 0 || __0 >= ship.allPlayerScripts.Length) return false;
            var player = ship.allPlayerScripts[__0];
            if (player == null || player.isPlayerDead || !player.isPlayerControlled) return false;

            int mask = ship.collidersRoomMaskDefaultAndPlayers;
            Vector3 destination;
            if (TryStandAt(__1, mask, out destination))
            {
                log.LogDebug("Teleporter trap accepted player slot " + __0 + " at " + destination);
                __1 = destination;
                return true;
            }

            var nodes = round.insideAINodes;
            if (nodes != null && nodes.Length > 0)
            {
                int start = Random.Range(0, nodes.Length);
                for (int i = 0; i < System.Math.Min(nodes.Length, 64); i++)
                {
                    var node = nodes[(start + i) % nodes.Length];
                    if (node == null || !TryStandAt(node.transform.position, mask, out destination)) continue;
                    log.LogInfo("Teleporter trap changed a blocked destination for player slot " + __0 + " to " + destination);
                    __1 = destination;
                    return true;
                }
            }
            log.LogWarning("Teleporter trap cancelled for player slot " + __0 + ": no clear interior landing point.");
            return false;
        }

        private static bool TryStandAt(Vector3 candidate, int mask, out Vector3 destination)
        {
            destination = default(Vector3);
            if (float.IsNaN(candidate.sqrMagnitude) || float.IsInfinity(candidate.sqrMagnitude)) return false;
            NavMeshHit nav;
            if (!NavMesh.SamplePosition(candidate, out nav, 1f, NavMesh.AllAreas)) return false;
            RaycastHit floor;
            if (!Physics.Raycast(nav.position + Vector3.up * 0.4f, Vector3.down, out floor, 0.85f, mask, QueryTriggerInteraction.Ignore)
                || floor.normal.y < 0.65f) return false;
            // Use a standing-player clearance volume. Keep its bottom just above the floor.
            if (Physics.CheckCapsule(floor.point + Vector3.up * 0.38f, floor.point + Vector3.up * 1.45f,
                0.34f, mask, QueryTriggerInteraction.Ignore)) return false;
            destination = floor.point + Vector3.up * 0.06f;
            return true;
        }

        private static bool CanApplyTeleport(EnemyAI __0)
        {
            return __0 != null && !__0.isEnemyDead && __0.agent != null && __0.agent.isActiveAndEnabled;
        }

        private static bool TryTeleportEnemy(NetworkBehaviour __instance, Collider __0)
        {
            if (!__instance.IsServer || !__instance.IsSpawned || __0 == null) return false;
            if (((NetworkVariable<float>)cooldown.GetValue(__instance)).Value > 0f) return false;
            var hitbox = __0.GetComponentInParent<EnemyAICollisionDetect>();
            EnemyAI enemy = hitbox != null ? hitbox.mainScript : __0.GetComponentInParent<EnemyAI>();
            if (!CanApplyTeleport(enemy) || !enemy.IsSpawned) return false;

            var enemies = (List<EnemyAI>)pending.GetValue(__instance);
            if (enemies.Contains(enemy)) return false;
            var round = RoundManager.Instance;
            var nodes = round == null ? null : round.insideAINodes;
            if (nodes == null || nodes.Length == 0) return false;

            int start = Random.Range(0, nodes.Length);
            var filter = new NavMeshQueryFilter { agentTypeID = enemy.agent.agentTypeID, areaMask = enemy.agent.areaMask };
            for (int offset = 0; offset < nodes.Length; offset++)
            {
                var node = nodes[(start + offset) % nodes.Length];
                NavMeshHit destination;
                if (node == null || !NavMesh.SamplePosition(node.transform.position, out destination, 6f, filter)) continue;
                enemies.Add(enemy);
                __instance.StartCoroutine((IEnumerator)teleport.Invoke(__instance, new object[] { enemy, destination.position }));
                prime.Invoke(__instance, null);
                break;
            }
            return false;
        }
    }
}
