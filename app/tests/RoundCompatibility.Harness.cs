using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using CEGACompany;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace BepInEx.Logging
{
    class ManualLogSource
    {
        public void LogInfo(string s) { }
        public void LogError(string s) { }
        public void LogWarning(string s) { }
    }
}
namespace HarmonyLib
{
    class Harmony { public void Patch(MethodInfo m, HarmonyMethod prefix = null, HarmonyMethod postfix = null, HarmonyMethod transpiler = null, HarmonyMethod finalizer = null) { } }
    class HarmonyMethod { public HarmonyMethod(Type type, string name) { } }
    class CodeInstruction
    {
        public OpCode opcode;
        public object operand;
        public List<Label> labels = new List<Label>();
        public CodeInstruction(OpCode op, object value = null) { opcode = op; operand = value; }
        public bool Calls(MethodInfo method) { return method == operand as MethodInfo; }
    }
    class AccessTools
    {
        const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        public static Type TypeByName(string name) { return Type.GetType(name); }
        public static MethodInfo Method(Type type, string name) { return type.GetMethod(name, Flags); }
        public static MethodInfo Method(Type type, string name, Type[] args) { return type.GetMethod(name, Flags, null, args, null); }
        public static MethodInfo DeclaredMethod(Type type, string name, Type[] args = null) { return Method(type, name); }
        public static FieldInfo Field(Type type, string name) { return type.GetField(name, Flags); }
        public static MethodInfo EnumeratorMoveNext(MethodInfo method) { throw new NotSupportedException(); }
        public static MethodInfo PropertyGetter(Type type, string name) { return type.GetProperty(name, Flags).GetGetMethod(); }
    }
}
namespace UnityEngine.SceneManagement
{
    struct Scene { public string name; public bool IsValid() { return false; } }
    static class SceneManager { public static Scene GetActiveScene() { return new Scene(); } }
}
namespace UnityEngine
{
    class Component { public GameObject gameObject; }
    class Transform : Component {
        public int childCount;
        public string name;
        public Transform parent;
        public T GetComponent<T>() where T : class { return null; }
    }
    class Object { public string name; }
    class Texture2D : Object { public bool isReadable; }
    static class Debug { public static void LogWarning(object message, Object context) { throw new Exception("unexpected log failure"); } }
    class GameObject
    {
        public string name;
        public Transform transform;
        public SceneManagement.Scene scene;
        public NetworkObject root = new NetworkObject();
        public T GetComponent<T>() where T : class { return root as T; }
        public T[] GetComponentsInChildren<T>(bool all) where T : class { return new T[] { root as T }; }
    }
}
class Level { public string PlanetName; }
class RoundManager : Component { public Level currentLevel; }
class StartOfRound : RoundManager
{
    public static StartOfRound Instance { get; set; }
    public object[] allPlayerScripts;
    public object playerTeleportedEvent;
    public int currentLevelID, randomMapSeed;
}
namespace Unity.Netcode
{
    class NetworkObject : Component { internal uint GlobalObjectIdHash; public bool IsSpawned; }
    enum NetworkPrefabOverride { None, Prefab }
    class NetworkPrefab
    {
        public GameObject Prefab;
        public NetworkPrefabOverride Override;
        // The shipping v81 getter has no setter or local backing field.
        public uint SourcePrefabGlobalObjectIdHash { get { return Prefab.root.GlobalObjectIdHash; } }
    }
    class NetworkPrefabs
    {
        public Dictionary<uint, NetworkPrefab> NetworkPrefabOverrideLinks = new Dictionary<uint, NetworkPrefab>();
        public List<NetworkPrefab> Prefabs = new List<NetworkPrefab>();
    }
    class NetworkConfig { public NetworkPrefabs Prefabs; }
    class NetworkManager
    {
        public static NetworkManager Singleton;
        public NetworkConfig NetworkConfig;
        public bool IsListening;
        public bool IsServer { get; set; }
        public event Action<ulong> OnClientConnectedCallback, OnClientDisconnectCallback;
        public bool HasCallbacks { get { return OnClientConnectedCallback != null || OnClientDisconnectCallback != null; } }
    }
}

namespace GameNetcodeStuff { class PlayerControllerB { } }
namespace TMPro
{
    class TMP_Text { public Transform transform; }
    class TextMeshPro : TMP_Text { }
    class TextMeshProUGUI : TMP_Text { }
    class TMP_Character { }
    class TMP_FontAsset : UnityEngine.Object
    {
        public Texture2D[] atlasTextures;
        public int atlasTextureCount { get { return atlasTextures.Length; } }
        public bool HasCharacter(int glyph) { return glyph == 0x428; }
    }
}

class RoundCompatibility
{
    public string[] CatNames;
    static void Check(bool valid, string message) { if (!valid) throw new Exception(message); }
    static NetworkPrefab Item(string name, uint hash)
    {
        var item = new NetworkPrefab { Prefab = new GameObject { name = name } };
        item.Prefab.root.GlobalObjectIdHash = hash;
        return item;
    }
    static bool Prefix(NetworkPrefabs list, NetworkPrefab item)
    {
        return (bool)AccessTools.Method(typeof(PrefabRegistrationFix), "SkipIdenticalPrefab")
            .Invoke(null, new object[] { list, item, false });
    }
    static ulong Register(params string[] order)
    {
        NetworkManager.Singleton = new NetworkManager();
        var list = new NetworkPrefabs();
        foreach (string name in order)
        {
            var item = Item(name, name == "KeySpawner" ? 0u : 42u);
            Check(Prefix(list, item), "new prefab skipped");
            uint hash = item.SourcePrefabGlobalObjectIdHash;
            Check(hash != 0 && !list.NetworkPrefabOverrideLinks.ContainsKey(hash), "NGO would reject the incoming entry");
            list.NetworkPrefabOverrideLinks.Add(hash, item);
            list.Prefabs.Add(item);
            foreach (var existing in list.Prefabs)
                Check(list.NetworkPrefabOverrideLinks[existing.SourcePrefabGlobalObjectIdHash] == existing, "wrong registry owner");
            Check(!Prefix(list, item), "repeated prefab");
        }
        Check(list.NetworkPrefabOverrideLinks.Count == order.Length, "unexpected link");
        return PrefabRegistrationFix.ComputeCanonicalMapHash(list.Prefabs);
    }
    static void TestRegistry()
    {
        Check(Register("DoorA", "DoorB", "DoorC", "KeySpawner") ==
            Register("KeySpawner", "DoorC", "DoorB", "DoorA"), "unstable registration order");
        var list = new NetworkPrefabs();
        NetworkManager.Singleton = new NetworkManager();
        var owner = Item("DoorA", 18);
        var incoming = Item("DoorB", 18);
        list.NetworkPrefabOverrideLinks.Add(18, owner);
        incoming.Prefab.root.IsSpawned = true;
        Prefix(list, incoming);
        Check(owner.SourcePrefabGlobalObjectIdHash == 18 && list.NetworkPrefabOverrideLinks[18] == owner &&
            incoming.SourcePrefabGlobalObjectIdHash == 18 && list.NetworkPrefabOverrideLinks.Count == 1, "failed rollback");
        NetworkManager.Singleton.IsListening = true;
        incoming.Prefab.root.IsSpawned = false;
        Prefix(list, incoming);
        Check(incoming.SourcePrefabGlobalObjectIdHash == 18 && owner.SourcePrefabGlobalObjectIdHash == 18, "live retarget");
        var zero = Item("zero", 0);
        Prefix(list, zero);
        Check(zero.SourcePrefabGlobalObjectIdHash == 0, "live zero retarget");
        NetworkManager.Singleton.IsListening = false;
        zero.Override = NetworkPrefabOverride.Prefab;
        Prefix(list, zero);
        Check(zero.SourcePrefabGlobalObjectIdHash == 0, "override retarget");
    }
    static void TestGuards()
    {
        var cat = new[] { new CodeInstruction(OpCodes.Ldfld, typeof(RoundCompatibility).GetField("CatNames")),
            new CodeInstruction(OpCodes.Ldlen), new CodeInstruction(OpCodes.Conv_I4), new CodeInstruction(OpCodes.Ble_S) };
        CatSaveIndexFix.CheckNameIndex(cat);
        Check(cat[3].opcode == OpCodes.Blt_S, "one-past-end save index accepted");
        bool rejected = false;
        try { CatSaveIndexFix.CheckNameIndex(cat); } catch (InvalidProgramException) { rejected = true; }
        Check(rejected, "unknown cat code accepted");
        Type callbacks = typeof(DisconnectCallbackFix);
        var manager = new NetworkManager { IsServer = true };
        Action<ulong> fn = delegate { };
        manager.OnClientConnectedCallback += fn;
        manager.OnClientDisconnectCallback += fn;
        foreach (string name in new[] { "RemoveConnect", "RemoveDisconnect" })
        {
            var remove = AccessTools.Method(callbacks, name);
            remove.Invoke(null, new object[] { manager, fn });
            remove.Invoke(null, new object[] { null, fn });
        }
        Check(!manager.HasCallbacks, "subscriptions leaked");
        MethodInfo server = AccessTools.Method(callbacks, "IsServer");
        Check(!(bool)server.Invoke(null, new object[] { null }) && (bool)server.Invoke(null, new object[] { manager }), "host guard");
        var enable = AccessTools.Method(typeof(CooldownLifecycleFix), "CanEnable");
        Check(!(bool)enable.Invoke(null, null), "menu trigger");
        StartOfRound.Instance = new StartOfRound { allPlayerScripts = new object[1], playerTeleportedEvent = new object() };
        Check((bool)enable.Invoke(null, null), "live trigger blocked");
        var il = new DynamicMethod("test", typeof(void), Type.EmptyTypes).GetILGenerator();
        var code = new List<CodeInstruction>(CooldownLifecycleFix.GuardUnsubscribe(new[] {
            new CodeInstruction(OpCodes.Nop),
            new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(StartOfRound), "Instance")),
            new CodeInstruction(OpCodes.Ldfld, typeof(StartOfRound).GetField("playerTeleportedEvent")),
            new CodeInstruction(OpCodes.Pop), new CodeInstruction(OpCodes.Ret) }, il));
        Check(code[0].opcode == OpCodes.Nop && code[2].opcode == OpCodes.Brfalse &&
            code[6].labels.Contains((Label)code[2].operand), "cleanup skipped or incorrect return");
    }
    static void TestAtlas()
    {
        var target = typeof(FontAtlasDiagnostics);
        AccessTools.Field(target, "log").SetValue(null, new BepInEx.Logging.ManualLogSource());
        var warning = AccessTools.Method(target, "LogAtlasWarning");
        var attempt = AccessTools.Method(target, "CanTryAdd");
        var texture = new Texture2D();
        var font = new TMPro.TMP_FontAsset { atlasTextures = new[] { texture } };
        FontAtlasDiagnostics.SetFallback(new TMPro.TMP_FontAsset());
        object[] args = { font, 0x428u, new TMPro.TMP_Character(), true };
        Check((bool)attempt.Invoke(null, args), "first attempt was lost");
        warning.Invoke(null, new object[] { "atlas", texture, font, 0x428u });
        Check(!(bool)attempt.Invoke(null, args) && args[2] == null && !(bool)args[3], "TMP fallback contract");
        args[1] = 0x429u;
        Check((bool)attempt.Invoke(null, args), "different glyph blocked");
        args[1] = 0x428u;
        texture.isReadable = true;
        Check((bool)attempt.Invoke(null, args), "recovered atlas blocked");
        texture.isReadable = false;
        font.atlasTextures = new[] { texture, new Texture2D() };
        Check((bool)attempt.Invoke(null, args), "replacement atlas blocked");
        FontAtlasDiagnostics.SetFallback(null);
        font.atlasTextures = new[] { texture };
        Check((bool)attempt.Invoke(null, args), "stale fallback after shutdown");
        Console.WriteLine("PASS: failed Cyrillic glyph, fallback, atlas replacement and recovery.");
    }
    static void Main()
    {
        TestRegistry();
        TestGuards();
        TestAtlas();
        Console.WriteLine("PASS: v81 registry, rollback, cat save index, disconnect callbacks and menu triggers.");
    }
}
