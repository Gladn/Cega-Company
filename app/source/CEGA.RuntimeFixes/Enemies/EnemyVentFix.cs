using System;
using HarmonyLib;

namespace CEGACompany
{
    internal static class EnemyVentFix
    {
        internal static void Install(Harmony harmony)
        {
            RpcExecution.Validate();
            var spawn = AccessTools.Method(typeof(RoundManager), "SpawnEnemyGameObject");
            if (spawn != null) harmony.Patch(spawn, finalizer: new HarmonyMethod(typeof(EnemyVentFix), "SpawnFailed"));
            PatchTarget.Apply(harmony, typeof(EnemyVentFix), PatchTarget.RequireMethod(typeof(EnemyVent), "SyncVentSpawnTimeClientRpc"), "ValidVentMessage");
        }

        // Observe the original exception without swallowing it or changing spawn authority.
        private static Exception SpawnFailed(Exception __exception, int __2)
        {
            if (__exception != null)
            {
                string kind = __exception.GetType().Name;
                FixLog.WarnLimited("spawn_exception:" + kind,
                    "CEGA outcome: Enemy.SpawnRejected op=spawn-" + __2 + " stage=spawn reason=exception" +
                    " enemyIndex=" + __2 + " exceptionKind=" + kind);
            }
            return __exception;
        }
        private static bool ValidVentMessage(EnemyVent __instance, int __1)
        {
            if (__instance == null) return false;
            if (!RpcExecution.Receiving(__instance)) return true; // preserve server broadcast
            RoundManager round = RoundManager.Instance;
            var enemies = round == null || round.currentLevel == null ? null : round.currentLevel.Enemies;
            if (enemies != null && __1 >= 0 && __1 < enemies.Count && enemies[__1] != null && enemies[__1].enemyType != null)
            {
                AccessTools.Field(typeof(EnemyVent), "roundManager").SetValue(__instance, round);
                return true;
            }
            int count = enemies == null ? -1 : enemies.Count;
            string reason = enemies == null ? "level_unavailable" : __1 < 0 || __1 >= count ? "index_out_of_range" : "enemy_missing";
            FixLog.WarnLimited("spawn:" + reason + ":" + __1 + ":" + count,
                "CEGA outcome: Enemy.SpawnRejected op=vent-" + __1 + " stage=receive reason=" + reason +
                " enemyIndex=" + __1 + " enemyCount=" + count + " authority=client");
            FixLog.Warn("vent:" + __1, "Rejected vent message for enemy index " + __1 + "; local count=" + (enemies == null ? -1 : enemies.Count) + ". Host/client enemy tables differ or level is not ready; no replacement enemy was chosen.");
            return false;
        }
    }
}
