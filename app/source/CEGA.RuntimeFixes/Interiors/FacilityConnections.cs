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
            log = logger;
            PatchTarget.Apply(harmony, typeof(FacilityConnections), target, "AdjustChance");
        }

        // All players with CEGA run the same policy with DunGen's existing random stream.
        // Only the active facility flow is affected; unrelated dungeons are left alone.
        private static void AdjustChance(ref float __0, object __1)
        {
            RoundManager round = RoundManager.Instance;
            if (round == null || __1 == null) return;
            object dungeon = dungeonField.GetValue(round);
            if (dungeon == null) return;
            object generator = generatorField.GetValue(dungeon);
            if (generator == null || !ReferenceEquals(flowField.GetValue(generator), __1)) return;

            float original = __0;
            __0 = DoorwayChancePolicy.IncreaseConnections(original);
            if (__0 != original && log != null)
                log.LogInfo("Facility connections: global doorway chance " + original + " -> " + __0 +
                    "; tile overrides and geometry preserved.");
        }
    }
}