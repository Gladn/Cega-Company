using HarmonyLib;
using Random = UnityEngine.Random;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CEGACompany
{
    internal static class EnemyTrapFix
    {
        private static FieldInfo cooldown, pending;
        private static MethodInfo teleport, prime;

        internal static void Install(Harmony harmony)
        {
            Type trap = PatchTarget.RequireType("LethalThings.MonoBehaviours.TeleporterTrap");
            cooldown = PatchTarget.RequireField(trap, "teleportCooldown");
            pending = PatchTarget.RequireField(trap, "teleportingAI");
            teleport = PatchTarget.RequireMethod(trap, "TeleportEnemyCoroutine");
            prime = PatchTarget.RequireMethod(trap, "PlayPrimeServerRpc");
            PatchTarget.Apply(harmony, typeof(EnemyTrapFix), PatchTarget.RequireMethod(trap, "OnTriggerStay"), "TryTeleportEnemy");
            PatchTarget.Apply(harmony, typeof(EnemyTrapFix), PatchTarget.RequireMethod(trap, "TeleportEnemy"), "CanApplyTeleport");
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
