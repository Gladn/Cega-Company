using HarmonyLib;

namespace CEGACompany
{
    internal static class EnemyVentFix
    {
        internal static void Install(Harmony harmony)
        {
            RpcExecution.Validate();
            PatchTarget.Apply(harmony, typeof(EnemyVentFix), PatchTarget.RequireMethod(typeof(EnemyVent), "SyncVentSpawnTimeClientRpc"), "ValidVentMessage");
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
            FixLog.Warn("vent:" + __1, "Rejected vent message for enemy index " + __1 + "; local count=" + (enemies == null ? -1 : enemies.Count) + ". Host/client enemy tables differ or level is not ready; no replacement enemy was chosen.");
            return false;
        }
    }
}
