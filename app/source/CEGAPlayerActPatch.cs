using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace CEGACompany
{
    internal static class PlayerActPatch
    {
        private static FieldInfo enemyField;
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, Act> acts = new ConditionalWeakTable<MaskedPlayerEnemy, Act>();

        private sealed class Act
        {
            public bool Started;
            public bool Ended;
            public float Until;
        }

        internal static void Install(Harmony harmony)
        {
            MethodInfo update = AccessTools.Method(typeof(MaskedPlayerEnemy), "Update");
            MethodInfo collide = AccessTools.Method(typeof(MaskedPlayerEnemy), "OnCollideWithPlayer");
            MethodInfo kill = AccessTools.Method(typeof(MaskedPlayerEnemy), "KillPlayerAnimationServerRpc");
            MethodInfo hit = AccessTools.Method(typeof(MaskedPlayerEnemy), "HitEnemy");
            if (update == null || collide == null || kill == null || hit == null)
                throw new MissingMethodException("MaskedPlayerEnemy act methods were not found.");
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(PlayerActPatch), "WatchPlayers"));
            harmony.Patch(collide, prefix: new HarmonyMethod(typeof(PlayerActPatch), "AllowAttack"));
            harmony.Patch(kill, prefix: new HarmonyMethod(typeof(PlayerActPatch), "AllowAttack"));
            harmony.Patch(hit, postfix: new HarmonyMethod(typeof(PlayerActPatch), "Struck"));
            Type revamp = AccessTools.TypeByName("LethalIntelligence.Patches.MaskedAIRevamp");
            if (revamp == null) return;
            MethodInfo chase = AccessTools.Method(revamp, "TargetAndKillPlayer");
            MethodInfo touch = AccessTools.Method(revamp, "OnCollideWithPlayer");
            if (chase != null) harmony.Patch(chase, prefix: new HarmonyMethod(typeof(PlayerActPatch), "AllowChase"));
            if (touch != null) harmony.Patch(touch, prefix: new HarmonyMethod(typeof(PlayerActPatch), "AllowChase"));
        }

        private static void WatchPlayers(MaskedPlayerEnemy __instance)
        {
            if (__instance == null || !__instance.IsServer || __instance.isEnemyDead) return;
            Act act = acts.GetValue(__instance, delegate(MaskedPlayerEnemy key) { return new Act(); });
            if (act.Ended) return;
            if (!act.Started)
            {
                if (Nearest(__instance, PlayerAct.NoticeDistance) == null) return;
                EnsureStarted(__instance);
            }
            if (Time.time >= act.Until) act.Ended = true;
            else KeepDistance(__instance);
        }

        private static bool AllowAttack(MaskedPlayerEnemy __instance)
        {
            if (__instance != null && __instance.IsServer) EnsureStarted(__instance);
            return !Acting(__instance);
        }

        private static bool AllowChase(object __instance)
        {
            MaskedPlayerEnemy enemy = EnemyOf(__instance);
            if (enemy != null && enemy.IsServer) EnsureStarted(enemy);
            return !Acting(enemy);
        }

        private static void Struck(MaskedPlayerEnemy __instance)
        {
            if (__instance == null || !__instance.IsServer) return;
            Act act = acts.GetValue(__instance, delegate(MaskedPlayerEnemy key) { return new Act(); });
            act.Started = true;
            act.Ended = true;
        }

        private static void EnsureStarted(MaskedPlayerEnemy enemy)
        {
            if (enemy == null || StartOfRound.Instance == null) return;
            Act act = acts.GetValue(enemy, delegate(MaskedPlayerEnemy key) { return new Act(); });
            if (act.Started || act.Ended) return;
            int seed = StartOfRound.Instance.randomMapSeed;
            int id = (int)enemy.NetworkObjectId;
            bool pretend = PlayerAct.Pretend(seed, id, MimicBalance.PretendChancePercent);
            act.Until = Time.time + PlayerAct.Seconds(seed, id, pretend);
            act.Started = true;
        }

        private static bool Acting(MaskedPlayerEnemy enemy)
        {
            Act act;
            if (enemy == null || !enemy.IsServer || !acts.TryGetValue(enemy, out act) || !act.Started || act.Ended) return false;
            if (Time.time >= act.Until)
            {
                act.Ended = true;
                return false;
            }
            return true;
        }

        private static MaskedPlayerEnemy EnemyOf(object revamp)
        {
            if (revamp == null) return null;
            Type type = revamp.GetType();
            if (enemyField == null || enemyField.DeclaringType != type)
                enemyField = type.GetField("maskedEnemy", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return enemyField == null ? null : enemyField.GetValue(revamp) as MaskedPlayerEnemy;
        }

        private static void KeepDistance(MaskedPlayerEnemy enemy)
        {
            PlayerControllerB player = Nearest(enemy, PlayerAct.PersonalSpace);
            if (player == null || enemy.agent == null || !enemy.agent.enabled || !enemy.agent.isOnNavMesh) return;
            Vector3 away = enemy.transform.position - player.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.04f) away = enemy.transform.right;
            away.Normalize();
            Vector3 spot = player.transform.position + away * (PlayerAct.PersonalSpace + 0.8f);
            NavMeshHit ground;
            if (NavMesh.SamplePosition(spot, out ground, 2f, NavMesh.AllAreas)) enemy.agent.SetDestination(ground.position);
        }

        private static PlayerControllerB Nearest(MaskedPlayerEnemy enemy, float range)
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return null;
            float limit = range * range;
            PlayerControllerB nearest = null;
            float best = limit;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (player == null || !player.isPlayerControlled || player.isPlayerDead) continue;
                Vector3 gap = player.transform.position - enemy.transform.position;
                gap.y = 0f;
                float square = gap.sqrMagnitude;
                if (square > best) continue;
                best = square;
                nearest = player;
            }
            return nearest;
        }
    }
}
