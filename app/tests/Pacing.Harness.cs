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
    public class DungeonFlow { public BranchMode BranchMode; public List<object> TileInjectionRules; public bool RestrictConnectionToSameSection; }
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
    public class PlacementData { public object GraphNode, GraphLine, InjectionData; public int BranchId; public bool IsOnMainPath; public DungeonArchetype Archetype = new DungeonArchetype(); }
    public class Tile { public bool OverrideConnectionChance; public float ConnectionChance = 1f; }
    public class TileProxy { public PlacementData Placement = new PlacementData(); public Tile PrefabTile = new Tile(); public List<DoorwayProxy> Doorways = new List<DoorwayProxy>(); }
    public class DoorwayProxy { public bool Used, IsDisabled; public object Socket; public UnityEngine.Vector3 LocalPosition, Position, Forward, Up; public UnityEngine.Quaternion LocalRotation; }
    public struct DoorwayPair { public TileProxy PreviousTile, NextTemplate; public DoorwayProxy PreviousDoorway, NextDoorway; }
    public class TilePlacementParameters { public object Node; }
    public class DoorwayPairFinder
    {
        public bool IsOnMainPath;
        public TileProxy PreviousTile;
        public DungeonProxy DungeonProxy;
        public DungeonFlow DungeonFlow;
        public TilePlacementParameters PlacementParameters = new TilePlacementParameters();
        public Queue<DoorwayPair> GetDoorwayPairs(int? maxCount) { return new Queue<DoorwayPair>(); }
    }
    public class DungeonProxy { public List<TileProxy> MainPathTiles = new List<TileProxy>(), AllTiles = new List<TileProxy>(); }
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
    public List<int> enemySpawnTimes = new List<int>();
    public EnemyVent[] allEnemyVents = new EnemyVent[0];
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
        Check(OpeningWave.HighRisk(" <color=red>S++</color> ") && OpeningWave.HighRisk("S")
            && !OpeningWave.HighRisk("Safe") && !OpeningWave.HighRisk(null), "rank labels");
        var assigned = new List<int> { 160, 120, 140 };
        int spread = OpeningWave.Spread(140, 120, 240, assigned);
        Check(spread >= 120 && spread < 240 && assigned.All(t => Math.Abs(t - spread) >= 20)
            && assigned.SequenceEqual(new[] {160, 120, 140}), "S-rank spacing and unchanged plan");
        host.currentLevel.riskLevel = "S+";
        host.currentHour = 2; host.timeScript.currentDayTime = 120;
        host.enemySpawnTimes.Add(150);
        int staggered = OpeningWave.StartTime(130, host);
        Check(staggered >= 140 && staggered < 240 && Math.Abs(staggered - 150) >= 20, "S-rank batch");
        host.currentLevel.riskLevel = "A"; host.enemySpawnTimes.Clear(); host.timeScript.currentDayTime = 0;
        host.currentHour = 2; Unchanged(host);
        host.currentHour = 0; host.enemyRushIndex = 0; Unchanged(host);
        host.enemyRushIndex = -1; host.currentLevel.currentWeather = LevelWeatherType.Eclipsed; Unchanged(host);
        host.currentLevel.currentWeather = LevelWeatherType.None; StartOfRound.Instance.isChallengeFile = true; Unchanged(host);
        StartOfRound.Instance.isChallengeFile = false; host.IsServer = false; Unchanged(host);
        OptionalBranches.Install(patch, null);
        var flow = host.dungeonGenerator.Generator.DungeonFlow = new DungeonFlow();
        var proxy = new DungeonProxy();
        LoopRoutes.Install(patch);
        var previous = new TileProxy();
        var entryDoor = new DoorwayProxy();
        var exitDoor = new DoorwayProxy { LocalPosition = new UnityEngine.Vector3 { z = 1 } };
        var template = new TileProxy();
        template.Doorways.Add(entryDoor); template.Doorways.Add(exitDoor);
        var socket = new DoorwayProxy { Forward = UnityEngine.Vector3.forward, Up = UnityEngine.Vector3.up };
        var target = new TileProxy(); target.Placement.IsOnMainPath = true;
        target.Doorways.Add(new DoorwayProxy {
            Position = new UnityEngine.Vector3 { z = -1 }, Forward = UnityEngine.Vector3.forward
        });
        proxy.AllTiles.Add(previous); proxy.AllTiles.Add(target);
        var finder = new DoorwayPairFinder { PreviousTile = previous, DungeonProxy = proxy, DungeonFlow = flow };
        var pairs = new Queue<DoorwayPair>();
        pairs.Enqueue(default(DoorwayPair));
        pairs.Enqueue(new DoorwayPair { PreviousDoorway = socket, NextTemplate = template, NextDoorway = entryDoor });
        LoopRoutes.PreferLoop(finder, ref pairs);
        Check(pairs.Peek().NextTemplate == template, "eligible shortcut was not preferred");
        target.Doorways[0].Used = true;
        var unchangedPairs = new Queue<DoorwayPair>();
        unchangedPairs.Enqueue(default(DoorwayPair));
        unchangedPairs.Enqueue(new DoorwayPair { PreviousDoorway = socket, NextTemplate = template, NextDoorway = entryDoor });
        LoopRoutes.PreferLoop(finder, ref unchangedPairs);
        Check(unchangedPairs.Peek().NextTemplate == null, "used doorway was preferred");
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
