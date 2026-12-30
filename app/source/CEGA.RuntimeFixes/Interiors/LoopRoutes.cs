using System;
using System.Collections.Generic;
using DunGen;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    internal static class LoopRoutes
    {
        internal static void Install(Harmony harmony)
        {
            var target = PatchTarget.RequireMethod(typeof(DoorwayPairFinder), "GetDoorwayPairs");
            if (target.ReturnType != typeof(Queue<DoorwayPair>))
                throw new MissingMethodException("Unexpected DunGen doorway candidate list.");
            PatchTarget.Apply(harmony, typeof(LoopRoutes), target, postfix: "PreferLoop");
        }

        // Reorder only candidates already accepted by DunGen. Placement, collision and
        // connection checks remain with the generator. No extra random draws.
        internal static void PreferLoop(DoorwayPairFinder __instance, ref Queue<DoorwayPair> __result)
        {
            var finder = __instance;
            var round = RoundManager.Instance;
            if (finder == null || __result == null || __result.Count < 2 || finder.IsOnMainPath ||
                finder.PreviousTile == null || finder.DungeonProxy == null || finder.DungeonFlow == null ||
                finder.PlacementParameters == null || finder.PlacementParameters.Node != null || round == null || round.dungeonGenerator == null ||
                round.dungeonGenerator.Generator == null ||
                !ReferenceEquals(round.dungeonGenerator.Generator.DungeonFlow, finder.DungeonFlow)) return;

            int best = -1, index = 0;
            foreach (DoorwayPair pair in __result)
            {
                if (index >= 24) break;
                if (CanCloseLoop(finder, pair)) { best = index; break; }
                ++index;
            }
            if (best <= 0) return;
            var result = new Queue<DoorwayPair>(__result.Count);
            index = 0;
            DoorwayPair first = default(DoorwayPair);
            foreach (DoorwayPair pair in __result)
            {
                if (index++ == best) first = pair;
            }
            // Keep the remaining candidates in their original order.
            result.Enqueue(first);
            index = 0;
            foreach (DoorwayPair pair in __result)
                if (index++ != best) result.Enqueue(pair);
            __result = result;
        }

        private static bool CanCloseLoop(DoorwayPairFinder finder, DoorwayPair pair)
        {
            var previous = pair.PreviousDoorway;
            var template = pair.NextTemplate;
            var entry = pair.NextDoorway;
            var tiles = finder.DungeonProxy.AllTiles;
            if (previous == null || template == null || entry == null || tiles == null ||
                template.Doorways == null || template.PrefabTile == null) return false;
            // This is the same socket alignment used by TileProxy.PositionBySocket.
            Quaternion rotation = Quaternion.LookRotation(-previous.Forward, previous.Up) * Quaternion.Inverse(entry.LocalRotation);
            Vector3 origin = previous.Position - rotation * entry.LocalPosition;
            int checks = 0;
            foreach (var exit in template.Doorways)
            {
                if (exit == entry || exit.IsDisabled) continue;
                Vector3 position = origin + rotation * exit.LocalPosition;
                Vector3 forward = rotation * (exit.LocalRotation * Vector3.forward);
                foreach (TileProxy tile in tiles)
                {
                    if (++checks > 512) return false;
                    if (tile == null || tile == finder.PreviousTile || tile.Placement == null ||
                        tile.Doorways == null) continue;
                    if (!tile.Placement.IsOnMainPath && tile.Placement.BranchId == finder.PreviousTile.Placement.BranchId) continue;
                    if (finder.DungeonFlow.RestrictConnectionToSameSection &&
                        !ReferenceEquals(tile.Placement.GraphLine, finder.PreviousTile.Placement.GraphLine)) continue;
                    if (tile.PrefabTile != null && tile.PrefabTile.OverrideConnectionChance && tile.PrefabTile.ConnectionChance <= 0f) continue;
                    if (template.PrefabTile.OverrideConnectionChance && template.PrefabTile.ConnectionChance <= 0f) continue;
                    foreach (var target in tile.Doorways)
                    {
                        if (++checks > 512) return false;
                        if (target == null || target.Used || target.IsDisabled || target.Socket != exit.Socket) continue;
                        if ((target.Position - position).sqrMagnitude < 0.00001f &&
                            Vector3.Dot(target.Forward, forward) < -0.99f) return true;
                    }
                }
            }
            return false;
        }
    }
}
