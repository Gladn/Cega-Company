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
                "PlotOutEnemiesForNextHour"), postfix: "Report", transpiler: "PaceSchedule");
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

        private static bool Ordinary(RoundManager round)
        {
            var game = StartOfRound.Instance;
            return round != null && round.IsServer && game != null && !game.isChallengeFile &&
                round.currentLevel != null && round.currentLevel.currentWeather != LevelWeatherType.Eclipsed &&
                round.timeScript != null && (int)rush.GetValue(round) == -1;
        }

        internal static bool HighRisk(string label)
        {
            if (string.IsNullOrEmpty(label)) return false;
            // Some moons colour the rank with TMP tags. Reject arbitrary names like "Safe".
            bool found = false;
            for (int i = 0; i < label.Length; ++i)
            {
                char ch = label[i];
                if (ch == '<')
                {
                    i = label.IndexOf('>', i + 1);
                    if (i < 0) return false;
                }
                else if (char.IsWhiteSpace(ch)) continue;
                else if (!found && (ch == 'S' || ch == 's')) found = true;
                else if (!found || (ch != '+' && ch != '-')) return false;
            }
            return found;
        }

        internal static int Count(int planned, RoundManager round)
        {
            if (!Ordinary(round) || (int)hour.GetValue(round) != 0) return planned;
            int count = Math.Min(planned, Math.Max(1, round.minEnemiesToSpawn));
            if (log != null) log.LogInfo("CEGA outcome: Enemy.OpeningWave op=vents stage=planned reason=opening"
                + " plannedCount=" + planned + " enemyCount=" + count);
            return count;
        }

        internal static int StartTime(int rolled, RoundManager round)
        {
            if (!Ordinary(round)) return rolled;
            int batch = (int)hour.GetValue(round);
            bool highRisk = HighRisk(round.currentLevel.riskLevel);
            if (batch != 0 && !highRisk) return rolled;
            float start = batch * round.timeScript.lengthOfHours;
            int low = (int)(start + 10);
            int end = (int)(start + round.timeScript.lengthOfHours * round.hourTimeBetweenEnemySpawnBatches);
            if (rolled < low || rolled >= end) return rolled;
            int first = Math.Max(low, (int)start + Math.Min(batch == 0 ? 45 : 20, (end - (int)start) / 2));
            if (highRisk) first = Math.Max(first, (int)round.timeScript.currentDayTime + 10);
            if (first >= end) return rolled; // Catch-up batch on a custom clock.
            int scheduled = first + (int)((long)(rolled - low) * (end - first) / (end - low));
            // Vanilla chooses the enemy *after* this roll. Separate all successful
            // assignments, including threats, without rerolling types or touching RPCs.
            if (highRisk) scheduled = Spread(scheduled, first, end, round.enemySpawnTimes);
            if (batch == 0 && log != null) log.LogInfo("CEGA outcome: Enemy.OpeningWave op=vents stage=scheduled reason=opening"
                + " rolledTime=" + rolled + " spawnTime=" + scheduled);
            return scheduled;
        }

        private const int TargetGap = 20;

        internal static int Spread(int desired, int first, int end, List<int> assigned)
        {
            if (assigned == null || assigned.Count == 0) return desired;
            // The game's list is sorted only after the loop. Never reorder it here.
            int[] sorted = assigned.ToArray();
            Array.Sort(sorted);
            int best = desired, bestGap = -1;
            for (int i = 0; i <= sorted.Length; ++i)
            {
                int left = i == 0 ? first - TargetGap : sorted[i - 1];
                int right = i == sorted.Length ? end - 1 + TargetGap : sorted[i];
                int gap = Math.Min(TargetGap, (right - left) / 2);
                int lo = Math.Max(first, left + gap), hi = Math.Min(end - 1, right - gap);
                if (i == 0) { gap = Math.Min(TargetGap, right - first); lo = first; hi = right - gap; }
                if (i == sorted.Length) { gap = Math.Min(TargetGap, end - 1 - left); lo = left + gap; hi = end - 1; }
                if (gap < bestGap || lo > hi) continue;
                int candidate = Math.Max(lo, Math.Min(hi, desired));
                if (gap > bestGap || Math.Abs(candidate - desired) <= Math.Abs(best - desired))
                {
                    bestGap = gap;
                    best = candidate;
                }
            }
            return best;
        }

        private static void Report(RoundManager __instance)
        {
            var round = __instance;
            if (log == null || !Ordinary(round) || !HighRisk(round.currentLevel.riskLevel)
                || round.allEnemyVents == null || round.enemySpawnTimes == null || round.enemySpawnTimes.Count == 0) return;
            int threats = 0, closePairs = 0, minGap = int.MaxValue;
            var vents = round.allEnemyVents;
            for (int i = 0; i < vents.Length; ++i)
            {
                if (!Threat(vents[i], round.enemySpawnTimes)) continue;
                ++threats;
                for (int j = 0; j < i; ++j)
                {
                    if (!Threat(vents[j], round.enemySpawnTimes)) continue;
                    int gap = (int)Math.Abs(vents[i].spawnTime - vents[j].spawnTime);
                    minGap = Math.Min(gap, minGap);
                    if (gap < TargetGap) ++closePairs;
                }
            }
            log.LogInfo("CEGA outcome: Enemy.WavePlan op=vents stage=planned reason=high_risk enemyCount="
                + round.enemySpawnTimes.Count + " threats=" + threats + " closePairs=" + closePairs
                + (threats > 1 ? " threatGap=" + minGap : ""));
        }

        private static bool Threat(EnemyVent vent, List<int> times)
        {
            return vent != null && vent.occupied && vent.enemyType != null && vent.enemyType.PowerLevel >= 2f
                && times.Contains((int)vent.spawnTime);
        }
    }
}
