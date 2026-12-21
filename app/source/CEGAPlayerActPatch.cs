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
        private static FieldInfo personalityField;
        private static Type revampType;
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, Act> acts = new ConditionalWeakTable<MaskedPlayerEnemy, Act>();

        private sealed class Act
        {
            public bool Started;
            public bool Ended;
            public float StartedAt;
            public float UnseenSince = -1f;
            public PlayerAct.Kind Temper = PlayerAct.Kind.Patient;
            public int LeadId = -1;
            public Vector3 LeadPos;
            public float LeadTime;
            public bool LeadMoving;
            public float NextSense;
            public float NextNotice;
            public float NextPath;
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
            revampType = AccessTools.TypeByName("LethalIntelligence.Patches.MaskedAIRevamp");
            if (revampType == null) return;
            personalityField = revampType.GetField("maskedPersonality", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo chase = AccessTools.Method(revampType, "TargetAndKillPlayer");
            MethodInfo touch = AccessTools.Method(revampType, "OnCollideWithPlayer");
            if (chase != null) harmony.Patch(chase, prefix: new HarmonyMethod(typeof(PlayerActPatch), "AllowChase"));
            if (touch != null) harmony.Patch(touch, prefix: new HarmonyMethod(typeof(PlayerActPatch), "AllowChase"));
            MethodInfo destroy = AccessTools.Method(typeof(MaskedPlayerEnemy), "OnDestroy");
            if (destroy != null) harmony.Patch(destroy, postfix: new HarmonyMethod(typeof(PlayerActPatch), "ReleaseVoice"));
            MethodInfo death = AccessTools.Method(typeof(MaskedPlayerEnemy), "KillEnemy");
            if (death != null) harmony.Patch(death, postfix: new HarmonyMethod(typeof(PlayerActPatch), "ReleaseVoice"));
        }

        private static void ReleaseVoice(MaskedPlayerEnemy __instance)
        {
            if (__instance == null) return;
            VoiceLibrary.ReleaseOwner(__instance.GetInstanceID());
        }

        private static void WatchPlayers(MaskedPlayerEnemy __instance)
        {
            if (__instance == null || !__instance.IsServer || __instance.isEnemyDead) return;
            Refresh(__instance);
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
            if (enemy == null) return;
            Act act = acts.GetValue(enemy, delegate(MaskedPlayerEnemy key) { return new Act(); });
            if (act.Started || act.Ended) return;
            if (Time.time < act.NextNotice) return;
            act.NextNotice = Time.time + 0.2f;
            if (!NoticePlayer(enemy)) return;
            act.StartedAt = Time.time;
            act.Temper = PlayerAct.Temper(Personality(enemy));
            act.Started = true;
        }

        internal static bool Lunging(MaskedPlayerEnemy enemy)
        {
            if (enemy == null || !enemy.IsServer) return false;
            Act act;
            if (!acts.TryGetValue(enemy, out act)) return false;
            return PlayerAct.Charge(act.Temper, act.Started && act.Ended, Living(enemy.targetPlayer));
        }

        private static bool Acting(MaskedPlayerEnemy enemy)
        {
            if (enemy == null || !enemy.IsServer) return false;
            Refresh(enemy);
            Act act;
            return acts.TryGetValue(enemy, out act) && act.Started && !act.Ended;
        }

        private static void Refresh(MaskedPlayerEnemy enemy)
        {
            if (enemy == null || enemy.isEnemyDead) return;
            EnsureStarted(enemy);
            Act act;
            if (!acts.TryGetValue(enemy, out act) || !act.Started || act.Ended) return;
            if (Time.time < act.NextSense) return;
            act.NextSense = Time.time + 0.2f;
            act.Temper = PlayerAct.Temper(Personality(enemy));
            bool watched = Watched(enemy);
            if (watched) act.UnseenSince = -1f;
            else if (act.UnseenSince < 0f) act.UnseenSince = Time.time;
            float unseen = act.UnseenSince < 0f ? 0f : Time.time - act.UnseenSince;
            if (PlayerAct.Release(act.Temper, Time.time - act.StartedAt, watched, unseen))
            {
                act.Ended = true;
                return;
            }
            StayNear(enemy, act);
        }

        private static string Personality(MaskedPlayerEnemy enemy)
        {
            if (revampType == null || personalityField == null || enemy == null) return null;
            Component revamp = enemy.GetComponent(revampType);
            if (revamp == null) return null;
            object value = personalityField.GetValue(revamp);
            return value == null ? null : value.ToString();
        }

        private static MaskedPlayerEnemy EnemyOf(object revamp)
        {
            if (revamp == null) return null;
            Type type = revamp.GetType();
            if (enemyField == null || enemyField.DeclaringType != type)
                enemyField = type.GetField("maskedEnemy", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return enemyField == null ? null : enemyField.GetValue(revamp) as MaskedPlayerEnemy;
        }

        private static bool Watched(MaskedPlayerEnemy enemy)
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return false;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (!Living(player)) continue;
                Vector3 eyes = Eyes(player);
                Vector3 chest = enemy.transform.position + Vector3.up * 1.6f;
                Vector3 gap = chest - eyes;
                float distance = Horizontal(player.transform.position, enemy.transform.position);
                Vector3 look = Look(player);
                look.y = 0f;
                Vector3 flat = gap;
                flat.y = 0f;
                if (look.sqrMagnitude < 0.01f || flat.sqrMagnitude < 0.01f) continue;
                if (distance > PlayerAct.WatchDistance) continue;
                float dot = Vector3.Dot(look.normalized, flat.normalized);
                if (dot < PlayerAct.LookDot) continue;
                if (PlayerAct.Looking(dot, distance, Blocked(eyes, chest, gap))) return true;
            }
            return false;
        }

        private static bool Blocked(Vector3 from, Vector3 to, Vector3 gap)
        {
            float length = gap.magnitude;
            if (length < 0.2f) return false;
            RaycastHit hit;
            if (!Physics.Raycast(from, gap / length, out hit, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            return hit.distance < length - 0.45f;
        }

        private static void StayNear(MaskedPlayerEnemy enemy, Act act)
        {
            PlayerActGate.PreemptMemory(enemy);
            if (Time.time < act.NextPath) return;
            act.NextPath = Time.time + 0.25f;
            PlayerControllerB player = Nearest(enemy, PlayerAct.WatchDistance + 4f);
            if (player == null || enemy.agent == null || !OnMesh(enemy.agent)) return;
            float gap = Horizontal(player.transform.position, enemy.transform.position);
            float want = PlayerAct.FollowDistance(act.Temper);
            bool moving = CrewMoving(act, player);
            Vector3 spot = enemy.transform.position;
            if (moving || gap < PlayerAct.CloseDistance(act.Temper) || gap > want + 0.8f)
            {
                Vector3 forward = player.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.01f)
                {
                    forward = player.transform.position - enemy.transform.position;
                    forward.y = 0f;
                }
                if (forward.sqrMagnitude < 0.01f) return;
                spot = player.transform.position - forward.normalized * want;
            }
            NavMeshHit ground;
            if (NavMesh.SamplePosition(spot, out ground, 2f, NavMesh.AllAreas)) enemy.agent.SetDestination(ground.position);
        }

        private static bool OnMesh(NavMeshAgent agent)
        {
            if (agent == null || !agent.enabled) return false;
            try { return agent.isOnNavMesh; }
            catch (Exception) { return false; }
        }

        private static bool CrewMoving(Act act, PlayerControllerB player)
        {
            Vector3 pos = player.transform.position;
            int id = (int)player.playerClientId;
            if (act.LeadId != id)
            {
                act.LeadId = id;
                act.LeadPos = pos;
                act.LeadTime = Time.time;
                act.LeadMoving = true;
                return true;
            }
            if (Time.time - act.LeadTime < 0.25f) return act.LeadMoving;
            Vector3 delta = pos - act.LeadPos;
            delta.y = 0f;
            act.LeadMoving = delta.sqrMagnitude > 0.04f;
            act.LeadPos = pos;
            act.LeadTime = Time.time;
            return act.LeadMoving;
        }

        private static Vector3 Eyes(PlayerControllerB player)
        {
            if (player.gameplayCamera != null) return player.gameplayCamera.transform.position;
            return player.transform.position + Vector3.up * 1.5f;
        }

        private static Vector3 Look(PlayerControllerB player)
        {
            if (player.gameplayCamera != null) return player.gameplayCamera.transform.forward;
            return player.transform.forward;
        }

        private static bool NoticePlayer(MaskedPlayerEnemy enemy)
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null || enemy == null) return false;
            float range = PlayerAct.NoticeDistance;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (!Living(player)) continue;
                Vector3 eyes = Eyes(player);
                Vector3 chest = enemy.transform.position + Vector3.up * 1.6f;
                Vector3 gap = chest - eyes;
                float vertical = player.transform.position.y - enemy.transform.position.y;
                float horizontal = HorizontalSquare(player.transform.position, enemy.transform.position);
                if (PlayerAct.Noticed(horizontal, vertical, range, Blocked(eyes, chest, gap), true)) return true;
            }
            return false;
        }

        private static PlayerControllerB Nearest(MaskedPlayerEnemy enemy, float range)
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null || enemy == null) return null;
            float best = range * range;
            PlayerControllerB nearest = null;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (!Living(player)) continue;
                float square = HorizontalSquare(player.transform.position, enemy.transform.position);
                if (square > best) continue;
                best = square;
                nearest = player;
            }
            return nearest;
        }

        private static bool Living(PlayerControllerB player)
        {
            return player != null && player.isPlayerControlled && !player.isPlayerDead;
        }

        internal static bool InScene(MaskedPlayerEnemy enemy)
        {
            return Acting(enemy);
        }

        private static float Horizontal(Vector3 a, Vector3 b)
        {
            return Mathf.Sqrt(HorizontalSquare(a, b));
        }

        private static float HorizontalSquare(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return x * x + z * z;
        }
    }

    public static class PlayerActGate
    {
        private static readonly AiLeaseBook<MaskedPlayerEnemy> memory = new AiLeaseBook<MaskedPlayerEnemy>();

        // Called on the Unity main thread by the two CEGA AI adapters.
        public static bool AcquireMemory(MaskedPlayerEnemy enemy, long operation, ulong owner, Action cancel)
        {
            if (enemy == null || !enemy.IsServer || !enemy.IsOwner || operation == 0 || cancel == null || PlayerActPatch.InScene(enemy)) return false;
            return memory.Acquire(enemy, operation, owner, cancel);
        }

        public static bool OwnsMemory(MaskedPlayerEnemy enemy, long operation, ulong owner)
        {
            return enemy != null && memory.Owns(enemy, operation, owner);
        }

        public static void ReleaseMemory(MaskedPlayerEnemy enemy, long operation, ulong owner)
        {
            if (enemy != null) memory.Release(enemy, operation, owner);
        }

        public static void PreemptMemory(MaskedPlayerEnemy enemy)
        {
            if (enemy != null) memory.Preempt(enemy);
        }

        public static bool SceneRunning(MaskedPlayerEnemy enemy)
        {
            return PlayerActPatch.InScene(enemy);
        }
    }
}
