using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    internal static class OpeningWave
    {
        private static FieldInfo hour, rush;
        private static ManualLogSource log;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            hour = PatchTarget.RequireField(typeof(RoundManager), "currentHour");
            rush = PatchTarget.RequireField(typeof(RoundManager), "enemyRushIndex");
            if (hour.FieldType != typeof(int) || rush.FieldType != typeof(int)) throw new MissingFieldException("Vent schedule");
            log = logger;
            PatchTarget.Apply(harmony, typeof(OpeningWave), PatchTarget.RequireMethod(typeof(RoundManager),
                "PlotOutEnemiesForNextHour"), transpiler: "PaceSchedule");
        }

        // Change the host's plan before AssignRandomEnemyToVent. Both the vent RPC
        // and enemySpawnTimes must see the same time. Never hold back a live vent.
        internal static IEnumerable<CodeInstruction> PaceSchedule(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var clamp = typeof(Mathf).GetMethod("Clamp", new[] { typeof(int), typeof(int), typeof(int) });
            var next = typeof(System.Random).GetMethod("Next", new[] { typeof(int), typeof(int) });
            var assign = PatchTarget.RequireMethod(typeof(RoundManager), "AssignRandomEnemyToVent");
            int countAt = code.FindIndex(i => i.Calls(clamp));
            int timeAt = code.FindIndex(i => i.Calls(next));
            int sendAt = code.FindIndex(i => i.Calls(assign));
            if (countAt < 0 || countAt >= timeAt || timeAt >= sendAt ||
                code.FindLastIndex(i => i.Calls(clamp)) != countAt ||
                code.FindLastIndex(i => i.Calls(next)) != timeAt ||
                code.FindLastIndex(i => i.Calls(assign)) != sendAt)
                throw new MissingMethodException("Unexpected vent scheduling logic.");
            InsertRule(code, timeAt, "StartTime");
            InsertRule(code, countAt, "Count");
            return code;
        }

        private static void InsertRule(List<CodeInstruction> code, int at, string rule)
        {
            code.Insert(at + 1, new CodeInstruction(OpCodes.Ldarg_0, null));
            code.Insert(at + 2, new CodeInstruction(OpCodes.Call, PatchTarget.RequireMethod(typeof(OpeningWave), rule)));
        }

        private static bool IsOpening(RoundManager round)
        {
            var game = StartOfRound.Instance;
            return round != null && round.IsServer && game != null && !game.isChallengeFile &&
                round.currentLevel != null && round.currentLevel.currentWeather != LevelWeatherType.Eclipsed &&
                round.timeScript != null && (int)hour.GetValue(round) == 0 && (int)rush.GetValue(round) == -1;
        }

        internal static int Count(int planned, RoundManager round)
        {
            if (!IsOpening(round)) return planned;
            int count = Math.Min(planned, Math.Max(1, round.minEnemiesToSpawn));
            if (log != null) log.LogInfo("CEGA outcome: Enemy.OpeningWave op=vents stage=planned reason=opening"
                + " plannedCount=" + planned + " enemyCount=" + count);
            return count;
        }

        internal static int StartTime(int rolled, RoundManager round)
        {
            if (!IsOpening(round)) return rolled;
            // Vanilla samples [10, end). Map into the later part of that same
            // interval, keeping variation even for a shorter modded day.
            int end = (int)(round.timeScript.lengthOfHours * round.hourTimeBetweenEnemySpawnBatches);
            int first = Math.Min(45, end / 2);
            if (first <= 10 || rolled < 10 || rolled >= end) return rolled;
            int scheduled = first + (int)((long)(rolled - 10) * (end - first) / (end - 10));
            if (log != null) log.LogInfo("CEGA outcome: Enemy.OpeningWave op=vents stage=scheduled reason=opening"
                + " rolledTime=" + rolled + " spawnTime=" + scheduled);
            return scheduled;
        }
    }
}
