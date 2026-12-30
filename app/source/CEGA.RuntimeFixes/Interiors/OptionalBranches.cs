using System;
using BepInEx.Logging;
using DunGen;
using DunGen.Graph;
using HarmonyLib;

namespace CEGACompany
{
    internal static class OptionalBranches
    {
        private static ManualLogSource log;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            var target = PatchTarget.RequireMethod(typeof(BranchCountHelper), "ComputeBranchCounts");
            var args = target.GetParameters();
            if (args.Length != 4 || args[0].ParameterType != typeof(DungeonFlow) ||
                args[2].ParameterType != typeof(DungeonProxy) || args[3].ParameterType != typeof(int[]).MakeByRefType())
                throw new MissingMethodException("Unexpected DunGen branch signature.");
            log = logger;
            PatchTarget.Apply(harmony, typeof(OptionalBranches), target, postfix: "Trim");
        }

        // All peers use the same path order and integer arithmetic. Never draw random
        // numbers here, remove a built tile or change a shared archetype.
        internal static void Trim(DungeonFlow __0, DungeonProxy __2, ref int[] __3)
        {
            var round = RoundManager.Instance;
            if (round == null || round.dungeonGenerator == null || round.dungeonGenerator.Generator == null ||
                __0 == null || !ReferenceEquals(round.dungeonGenerator.Generator.DungeonFlow, __0) ||
                __0.BranchMode != BranchMode.Local || (__0.TileInjectionRules != null && __0.TileInjectionRules.Count != 0) ||
                __2 == null || __2.MainPathTiles == null || __3 == null || __3.Length != __2.MainPathTiles.Count) return;

            int total = 0, optional = 0;
            for (int i = 0; i < __3.Length; i++)
            {
                total += __3[i];
                optional += Removable(__2.MainPathTiles[i], __3[i]);
            }
            int budget = Math.Min(total / 4, optional / 2);
            if (budget == 0) return;

            // Spread the reduction along the path rather than emptying the entrance.
            int carry = optional / 2;
            for (int i = 0; i < __3.Length; i++)
            {
                carry += Removable(__2.MainPathTiles[i], __3[i]) * budget;
                __3[i] -= carry / optional;
                carry %= optional;
            }
            if (log != null) log.LogInfo("CEGA outcome: Facility.Branches op=layout stage=planned reason=optional"
                + " branchesBefore=" + total + " branchesAfter=" + (total - budget));
        }

        private static int Removable(TileProxy tile, int count)
        {
            if (count < 1 || tile == null || tile.Placement == null || tile.Placement.GraphNode != null ||
                tile.Placement.InjectionData != null) return 0;
            var rule = tile.Placement.Archetype;
            if (rule == null || rule.BranchCount == null || rule.BranchingDepth == null ||
                (rule.BranchStartTileSets != null && rule.BranchStartTileSets.Count > 0) ||
                (rule.BranchCapTileSets != null && rule.BranchCapTileSets.Count > 0)) return 0;
            // Preserve a route into deeper wings and every local minimum.
            int floor = Math.Max(rule.BranchCount.Min, rule.BranchingDepth.Max > 2 ? 1 : 0);
            return Math.Max(0, count - floor);
        }
    }
}
