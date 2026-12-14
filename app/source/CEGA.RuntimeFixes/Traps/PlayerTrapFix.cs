using BepInEx.Logging;
using HarmonyLib;
using Random = UnityEngine.Random;
using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CEGACompany
{
    internal static class PlayerTrapFix
    {
        private static ManualLogSource log;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            RpcExecution.Validate();
            Type trap = PatchTarget.RequireType("LethalThings.MonoBehaviours.TeleporterTrap");
            PatchTarget.Apply(harmony, typeof(PlayerTrapFix), PatchTarget.RequireMethod(trap, "TeleportPlayerServerRpc"), "ValidatePlayerDestination");
        }

        private static bool ValidatePlayerDestination(NetworkBehaviour __instance, int __0, ref Vector3 __1)
        {
            // Validate the request on the server immediately before the trap broadcasts it.
            if (!RpcExecution.Receiving(__instance)) return true;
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
    }
}
