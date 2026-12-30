using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace CEGACompany
{
    internal static class FacilityConnections
    {
        private static FieldInfo dungeonField;
        private static FieldInfo generatorField;
        private static FieldInfo flowField;
        private static ManualLogSource log;
        private static FieldInfo tilesField, connectionsField;
        private static PropertyInfo endpointA, endpointB, doorwayTile;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            Type proxy = PatchTarget.RequireType("DunGen.DungeonProxy");
            MethodInfo target = PatchTarget.RequireMethod(proxy, "ConnectOverlappingDoorways");
            ParameterInfo[] args = target.GetParameters();
            if (args.Length != 3 || args[0].ParameterType != typeof(float) ||
                args[1].ParameterType.FullName != "DunGen.Graph.DungeonFlow")
                throw new MissingMethodException("Unexpected DunGen doorway connection signature.");

            dungeonField = PatchTarget.RequireField(typeof(RoundManager), "dungeonGenerator");
            generatorField = PatchTarget.RequireField(dungeonField.FieldType, "Generator");
            flowField = PatchTarget.RequireField(generatorField.FieldType, "DungeonFlow");
            tilesField = PatchTarget.RequireField(proxy, "AllTiles");
            connectionsField = PatchTarget.RequireField(proxy, "Connections");
            Type connection = PatchTarget.RequireType("DunGen.ProxyDoorwayConnection");
            Type doorway = PatchTarget.RequireType("DunGen.DoorwayProxy");
            endpointA = AccessTools.Property(connection, "A");
            endpointB = AccessTools.Property(connection, "B");
            doorwayTile = AccessTools.Property(doorway, "TileProxy");
            if (endpointA == null || endpointB == null || doorwayTile == null) throw new MissingMemberException("DunGen doorway properties");
            log = logger;
            PatchTarget.Apply(harmony, typeof(FacilityConnections), target, "AdjustChance", "ReportConnections");
        }

        // All players with CEGA run the same policy with DunGen's existing random stream.
        // Only the active facility flow is affected; unrelated dungeons are left alone.
        private static void AdjustChance(object __instance, ref float __0, object __1, out GraphSnapshot __state)
        {
            __state = null;
            RoundManager round = RoundManager.Instance;
            if (round == null || __1 == null) return;
            object dungeon = dungeonField.GetValue(round);
            if (dungeon == null) return;
            object generator = generatorField.GetValue(dungeon);
            if (generator == null || !ReferenceEquals(flowField.GetValue(generator), __1)) return;

            // Let DunGen connect compatible overlapping doorways, respecting tile overrides.
            __0 = DoorwayChancePolicy.IncreaseConnections(__0);
            __state = ReadGraph(__instance);
        }

        private static GraphSnapshot ReadGraph(object proxy)
        {
            var graph = new GraphSnapshot();
            var tiles = tilesField.GetValue(proxy) as System.Collections.IEnumerable;
            var connections = connectionsField.GetValue(proxy) as System.Collections.IEnumerable;
            if (tiles == null || connections == null) return null;
            foreach (object tile in tiles)
                if (tile != null && !graph.Degrees.ContainsKey(tile)) graph.Degrees.Add(tile, 0);
            foreach (object connection in connections)
            {
                if (connection == null) continue;
                object a = endpointA.GetValue(connection);
                object b = endpointB.GetValue(connection);
                if (a == null || b == null) continue;
                object left = doorwayTile.GetValue(a);
                object right = doorwayTile.GetValue(b);
                if (left == null || right == null || ReferenceEquals(left, right) ||
                    !graph.Degrees.ContainsKey(left) || !graph.Degrees.ContainsKey(right)) continue;
                graph.Degrees[left]++;
                graph.Degrees[right]++;
                graph.Edges++;
                graph.Join(left, right);
            }
            return graph;
        }

        private static void ReportConnections(object __instance, GraphSnapshot __state)
        {
            if (__state == null || log == null) return;
            GraphSnapshot after = ReadGraph(__instance);
            if (after == null) return;
            log.LogInfo("CEGA outcome: Facility.Layout op=layout stage=connected reason=geometry" +
                " tiles=" + after.Degrees.Count + " connectionsBefore=" + __state.Edges +
                " connectionsAfter=" + after.Edges + " deadEndsBefore=" + __state.DeadEnds +
                " deadEndsAfter=" + after.DeadEnds + " loopsBefore=" + __state.Loops +
                " loopsAfter=" + after.Loops);
        }

        private sealed class GraphSnapshot
        {
            internal readonly System.Collections.Generic.Dictionary<object, int> Degrees =
                new System.Collections.Generic.Dictionary<object, int>();
            internal int Edges;
            internal int Loops;
            private readonly System.Collections.Generic.Dictionary<object, object> parents =
                new System.Collections.Generic.Dictionary<object, object>();
            private object Root(object tile)
            {
                object parent;
                while (parents.TryGetValue(tile, out parent))
                {
                    object next;
                    if (!parents.TryGetValue(parent, out next)) return parent;
                    parents[tile] = next;
                    tile = next;
                }
                return tile;
            }
            internal void Join(object left, object right)
            {
                object a = Root(left), b = Root(right);
                if (ReferenceEquals(a, b)) Loops++;
                else parents[a] = b;
            }
            internal int DeadEnds
            {
                get
                {
                    int count = 0;
                    foreach (int degree in Degrees.Values) if (degree == 1) count++;
                    return count;
                }
            }
        }
    }
}
