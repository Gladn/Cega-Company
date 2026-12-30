using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CEGACompany;
using DunGen;
using DunGen.Graph;
using HarmonyLib;
using LethalLevelLoader;

namespace DunGen.Graph
{
    public class DungeonFlow { public BranchMode BranchMode; public List<object> TileInjectionRules; }
}
namespace DunGen
{
    public enum BranchMode { Local, Global, Section }
    public class IntRange { public int Min, Max; }
    public class DungeonArchetype
    {
        public IntRange BranchCount = new IntRange(), BranchingDepth = new IntRange();
        public List<object> BranchStartTileSets, BranchCapTileSets;
    }
    public class PlacementData { public object GraphNode, InjectionData; public DungeonArchetype Archetype = new DungeonArchetype(); }
    public class TileProxy { public PlacementData Placement = new PlacementData(); }
    public class DungeonProxy { public List<TileProxy> MainPathTiles = new List<TileProxy>(); }
    public class BranchCountHelper { public static void ComputeBranchCounts(DungeonFlow flow, object rng, DungeonProxy proxy, ref int[] counts) {} }
    public class DungeonGenerator { public DungeonFlow DungeonFlow; }
    public class RuntimeDungeon { public DungeonGenerator Generator = new DungeonGenerator(); }
}
namespace LethalLevelLoader
{
    public class DungeonManager {}
    public class ExtendedLevel { public string NumberlessPlanetName; public SelectableLevel SelectableLevel = new SelectableLevel(); }
    public class ExtendedDungeonFlow { public string DungeonName; }
    public class ExtendedDungeonFlowWithRarity
    {
        public ExtendedDungeonFlow extendedDungeonFlow;
        public int rarity;
        public ExtendedDungeonFlowWithRarity(ExtendedDungeonFlow flow, int weight) { extendedDungeonFlow = flow; rarity = weight; }
    }
}
public partial class RoundManager
{
    public int currentHour, enemyRushIndex = -1, minEnemiesToSpawn, hourTimeBetweenEnemySpawnBatches = 2;
    public TimeOfDay timeScript = new TimeOfDay { lengthOfHours = 60 };
    public RuntimeDungeon dungeonGenerator = new RuntimeDungeon();
    public void PlotOutEnemiesForNextHour() {}
    public bool AssignRandomEnemyToVent(EnemyVent vent, float time) { return true; }
}

internal static class PacingHarness
{
    static void Check(bool ok, string error) { if (!ok) throw new Exception(error); }
    internal static void Run()
    {
        var host = RoundManager.Instance = new RoundManager { IsServer = true, currentLevel = new SelectableLevel() };
        StartOfRound.Instance = new StartOfRound();
        var patch = new Harmony("fixture.pacing");
        OpeningWave.Install(patch, null);
        var code = new List<CodeInstruction> {
            new CodeInstruction(OpCodes.Call, typeof(UnityEngine.Mathf).GetMethod("Clamp", new[] {typeof(int),typeof(int),typeof(int)})),
            new CodeInstruction(OpCodes.Callvirt, typeof(Random).GetMethod("Next", new[] {typeof(int),typeof(int)})),
            new CodeInstruction(OpCodes.Call, typeof(RoundManager).GetMethod("AssignRandomEnemyToVent"))
        };
        var result = OpeningWave.PaceSchedule(code).ToArray();
        Check(result.Length == 7 && result[2].Calls(AccessTools.Method(typeof(OpeningWave),"Count"))
            && result[5].Calls(AccessTools.Method(typeof(OpeningWave),"StartTime")) && result[6] == code[2], "vent plan patch sites");
        code.Insert(1, code[1]);
        bool refused = false;
        try { OpeningWave.PaceSchedule(code); } catch (MissingMethodException) { refused = true; }
        Check(refused, "ambiguous vent scheduling logic");
        Check(OpeningWave.Count(0,host) == 0 && OpeningWave.Count(5,host) == 1, "first batch bounds");
        host.minEnemiesToSpawn = 2;
        Check(OpeningWave.Count(4,host) == 2 && OpeningWave.Count(1,host) == 1, "forced minimum");
        host.minEnemiesToSpawn = 0;
        for (int i = 10; i < 120; i++) {
            int scheduled = OpeningWave.StartTime(i,host);
            Check(scheduled >= 45 && scheduled >= i && scheduled < 120, "scheduled outside first wave");
        }
        host.timeScript.lengthOfHours = 9;
        Check(OpeningWave.StartTime(11,host) == 11, "short custom day");
        host.timeScript.lengthOfHours = 60;
        host.currentHour = 2; Unchanged(host);
        host.currentHour = 0; host.enemyRushIndex = 0; Unchanged(host);
        host.enemyRushIndex = -1; host.currentLevel.currentWeather = LevelWeatherType.Eclipsed; Unchanged(host);
        host.currentLevel.currentWeather = LevelWeatherType.None; StartOfRound.Instance.isChallengeFile = true; Unchanged(host);
        StartOfRound.Instance.isChallengeFile = false; host.IsServer = false; Unchanged(host);
        OptionalBranches.Install(patch, null);
        var flow = host.dungeonGenerator.Generator.DungeonFlow = new DungeonFlow();
        var proxy = new DungeonProxy();
        for (int i=0; i<10; i++) proxy.MainPathTiles.Add(new TileProxy());
        var tiles = proxy.MainPathTiles;
        tiles[0].Placement.GraphNode = new object();
        tiles[1].Placement.Archetype.BranchCount.Min = 1;
        tiles[2].Placement.Archetype.BranchCapTileSets = new List<object> {new object()};
        tiles[3].Placement.Archetype.BranchingDepth.Max = 5;
        tiles[4].Placement.InjectionData = new object();
        var counts = Enumerable.Repeat(1,10).ToArray();
        var other = (int[])counts.Clone();
        OptionalBranches.Trim(flow, proxy, ref counts);
        Check(counts.Sum() == 8 && counts.Take(5).All(c => c == 1), "protected branch or reduction budget");
        host.IsServer = true;
        OptionalBranches.Trim(flow, proxy, ref other);
        Check(counts.SequenceEqual(other), "host and client diverged");
        var untouched = Enumerable.Repeat(1,10).ToArray();
        OptionalBranches.Trim(new DungeonFlow(), proxy, ref untouched);
        flow.BranchMode = BranchMode.Global; OptionalBranches.Trim(flow, proxy, ref untouched);
        flow.BranchMode = BranchMode.Local; flow.TileInjectionRules = new List<object> {new object()};
        OptionalBranches.Trim(flow, proxy, ref untouched);
        Check(untouched.Sum() == 10, "foreign or scripted flow");
        var level = new ExtendedLevel { NumberlessPlanetName = "Assurance" };
        var entry = new ExtendedDungeonFlowWithRarity(new ExtendedDungeonFlow {DungeonName = "Storehouse"}, 1200);
        var pool = new List<ExtendedDungeonFlowWithRarity> { entry, new ExtendedDungeonFlowWithRarity(new ExtendedDungeonFlow(), 300) };
        InteriorVariety.BalancePool(level,pool);
        Check(pool[0].rarity == 1200,"foreign moon");
        level.NumberlessPlanetName = "Experimentation";
        InteriorVariety.BalancePool(level,pool);
        Check(pool[0].rarity == 300 && entry.rarity == 1200,"shared entry mutated");
        patch.UnpatchSelf();
        RoundManager.Instance = null; StartOfRound.Instance = null;
        Console.WriteLine("PASS: opening wave, deterministic branch reduction and interior pool.");
    }

    static void Unchanged(RoundManager round)
    {
        Check(OpeningWave.Count(5,round) == 5 && OpeningWave.StartTime(10,round) == 10,"non-opening wave changed");
    }
}
