using System;
using System.Collections.Generic;
using HarmonyLib;
using LethalLevelLoader;

namespace CEGACompany
{
    internal static class InteriorVariety
    {
        internal static void Install(Harmony harmony)
        {
            var target = PatchTarget.RequireMethod(typeof(DungeonManager), "GetValidExtendedDungeonFlows");
            PatchTarget.Apply(harmony, typeof(InteriorVariety), target, postfix: "BalancePool");
        }

        // Change only the current roll (including terminal simulations), never an asset
        // or a level's permanent matching rules. The host still draws and broadcasts it.
        internal static void BalancePool(ExtendedLevel __0, List<ExtendedDungeonFlowWithRarity> __result)
        {
            if (__0 == null || __0.SelectableLevel == null || __result == null || __result.Count < 2 ||
                !string.Equals(__0.NumberlessPlanetName, "Experimentation", StringComparison.OrdinalIgnoreCase)) return;
            for (int i = 0; i < __result.Count; i++)
            {
                var match = __result[i];
                if (match == null || match.rarity != 1200 || match.extendedDungeonFlow == null ||
                    !string.Equals(match.extendedDungeonFlow.DungeonName, "Storehouse", StringComparison.OrdinalIgnoreCase)) continue;
                __result[i] = new ExtendedDungeonFlowWithRarity(match.extendedDungeonFlow, 300);
            }
        }
    }
}
