using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace CEGACompany
{
    internal static class PlayerMotionPatch
    {
        private static FieldInfo enemyField;
        private static FieldInfo agentField;
        private static FieldInfo crouchField;
        private static FieldInfo runningField;
        private static FieldInfo crouchingField;
        private static FieldInfo stareField;
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, GaitMark> gaits = new ConditionalWeakTable<MaskedPlayerEnemy, GaitMark>();
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, GlanceMark> glances = new ConditionalWeakTable<MaskedPlayerEnemy, GlanceMark>();

        private sealed class GaitMark
        {
            public int Gait = -1;
        }

        private sealed class GlanceMark
        {
            public bool Shortened;
        }

        internal static void Install(Harmony harmony)
        {
            MethodInfo update = AccessTools.Method(typeof(MaskedPlayerEnemy), "Update");
            MethodInfo late = AccessTools.Method(typeof(MaskedPlayerEnemy), "LateUpdate");
            MethodInfo hands = AccessTools.Method(typeof(MaskedPlayerEnemy), "SetHandsOutServerRpc");
            runningField = AccessTools.Field(typeof(MaskedPlayerEnemy), "running");
            crouchingField = AccessTools.Field(typeof(MaskedPlayerEnemy), "crouching");
            stareField = AccessTools.Field(typeof(MaskedPlayerEnemy), "stopAndStareTimer");
            if (update == null || late == null) throw new MissingMethodException("MaskedPlayerEnemy movement methods were not found.");
            if (runningField == null || crouchingField == null || stareField == null) throw new MissingFieldException("MaskedPlayerEnemy gait fields were not found.");
            if (hands == null || hands.GetParameters().Length != 1 || hands.GetParameters()[0].ParameterType != typeof(bool))
                throw new MissingMethodException("MaskedPlayerEnemy.SetHandsOutServerRpc(bool) was not found.");
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(PlayerMotionPatch), "Glance"));
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(PlayerMotionPatch), "MatchPlayer"));
            harmony.Patch(late, postfix: new HarmonyMethod(typeof(PlayerMotionPatch), "FaceTravel"));
            harmony.Patch(hands, prefix: new HarmonyMethod(typeof(PlayerMotionPatch), "KeepHandsDown"));
            Type revamp = AccessTools.TypeByName("LethalIntelligence.Patches.MaskedAIRevamp");
            if (revamp == null) return;
            MethodInfo selector = AccessTools.Method(revamp, "MovementAnimationSelector");
            if (selector == null) throw new MissingMethodException("LethalIntelligence movement selector was not found.");
            harmony.Patch(selector, postfix: new HarmonyMethod(typeof(PlayerMotionPatch), "RememberGait"));
        }

        private static void KeepHandsDown(ref bool __0)
        {
            __0 = false;
        }

        private static void RememberGait(object __instance)
        {
            if (__instance == null) return;
            Type type = __instance.GetType();
            if (enemyField == null || enemyField.DeclaringType != type) enemyField = type.GetField("maskedEnemy", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (agentField == null || agentField.DeclaringType != type) agentField = type.GetField("agent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (crouchField == null || crouchField.DeclaringType != type) crouchField = type.GetField("isCrouched", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (enemyField == null || agentField == null) return;
            MaskedPlayerEnemy enemy = enemyField.GetValue(__instance) as MaskedPlayerEnemy;
            NavMeshAgent agent = agentField.GetValue(__instance) as NavMeshAgent;
            if (enemy == null || agent == null) return;
            bool crouched = false;
            object variable = crouchField == null ? null : crouchField.GetValue(__instance);
            if (variable != null)
            {
                PropertyInfo value = variable.GetType().GetProperty("Value");
                object flag = value == null ? null : value.GetValue(variable, null);
                crouched = flag is bool && (bool)flag;
            }
            bool running = (bool)runningField.GetValue(enemy);
            gaits.GetValue(enemy, delegate(MaskedPlayerEnemy key) { return new GaitMark(); }).Gait = PlayerMotion.Gait(agent.speed, crouched, running);
        }

        [HarmonyPriority(Priority.First)]
        private static void Glance(MaskedPlayerEnemy __instance)
        {
            if (__instance == null || __instance.isEnemyDead || __instance.inSpecialAnimation) return;
            float timer = (float)stareField.GetValue(__instance);
            GlanceMark mark = glances.GetValue(__instance, delegate(MaskedPlayerEnemy key) { return new GlanceMark(); });
            if (timer <= 0f)
            {
                mark.Shortened = false;
                return;
            }
            if (mark.Shortened || !PlayerMotion.FreshStare(timer)) return;
            stareField.SetValue(__instance, PlayerMotion.GlanceSeconds);
            mark.Shortened = true;
        }

        [HarmonyPriority(Priority.Last)]
        private static void MatchPlayer(MaskedPlayerEnemy __instance, ref bool ___handsOut, ref bool ___running, ref bool ___crouching)
        {
            if (__instance == null || __instance.agent == null) return;
            if (__instance.creatureAnimator != null) __instance.creatureAnimator.SetBool("HandsOut", false);
            ___handsOut = false;
            if (__instance.isEnemyDead || __instance.inSpecialAnimation) return;
            GaitMark mark;
            int gait = gaits.TryGetValue(__instance, out mark) ? mark.Gait : -1;
            if (gait < 0)
            {
                if (!___running && !___crouching && __instance.agent.speed < 0.05f) return;
                gait = ___crouching ? 1 : ___running ? 2 : 3;
            }
            float speed = PlayerMotion.AppliedSpeed(gait, CrewWalk());
            __instance.agent.speed = PlayerMotion.Pace(speed, PlayerActPatch.Lunging(__instance));
        }

        [HarmonyPriority(Priority.Last)]
        private static void FaceTravel(MaskedPlayerEnemy __instance)
        {
            if (__instance == null || __instance.agent == null) return;
            Vector3 travel = __instance.agent.velocity;
            travel.y = 0f;
            if (!PlayerMotion.FaceTravel(travel.sqrMagnitude, __instance.inSpecialAnimation)) return;
            Quaternion facing = Quaternion.LookRotation(travel);
            __instance.transform.rotation = Quaternion.RotateTowards(__instance.transform.rotation, facing, PlayerMotion.TurnDegreesPerSecond * Time.deltaTime);
        }

        private static float CrewWalk()
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return PlayerMotion.WalkSpeed;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (player != null && player.isPlayerControlled && player.movementSpeed > 0.1f) return player.movementSpeed;
            }
            return PlayerMotion.WalkSpeed;
        }
    }
}
