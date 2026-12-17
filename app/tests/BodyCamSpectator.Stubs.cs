// Compile-time test doubles only. Never include these in a shipped plugin.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    public class Object { public string name; }
    public class Component : Object
    {
        public Transform transform { get; set; }
        public Component GetComponent(Type type) { return null; }
        public T GetComponent<T>() where T : class { return null; }
    }
    public class Behaviour : Component
    {
        public bool isActiveAndEnabled { get; set; }
    }
    public class Transform : Component { public object position, rotation; }
    public struct Color32 { public byte r,g,b,a; }
    public enum TextureFormat { RGBA32 }
    public static class SystemInfo { public static bool supportsAsyncGPUReadback; }
    public class Camera : Behaviour { public bool enabled; public float nearClipPlane, farClipPlane; public int cullingMask; public RenderTexture targetTexture; }
    public class Texture : Object {}
    public class Renderer : Component { public Material[] materials, sharedMaterials; public void GetPropertyBlock(MaterialPropertyBlock block, int index) {} }
    public class Material : Object { public Texture mainTexture; public Shader shader; public bool HasProperty(string slot) { return false; } public Texture GetTexture(string slot) { return null; } public void SetTexture(string slot, Texture texture) {} }
    public class Shader : Object {}
    public class MaterialPropertyBlock { public bool isEmpty; }
    public struct Rect { public Rect(float x,float y,float w,float h) {} }
    public enum ScaleMode { ScaleToFit }
    public enum KeyCode { F8 }
    public static class Input { public static bool GetKeyDown(KeyCode key) { return false; } }
    public static class GUI { public static void DrawTexture(Rect r, Texture t, ScaleMode mode, bool alpha) {} public static void Label(Rect r,string text) {} }
    public class RenderTexture : Texture { public bool IsCreated() { return true; } }
    public static class Time
    {
        public static float unscaledTime { get; set; }
    }
}

namespace BepInEx
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class BepInPlugin : Attribute
    {
        public BepInPlugin(string id, string name, string version) {}
    }
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class BepInDependency : Attribute
    {
        public enum DependencyFlags { HardDependency }
        public BepInDependency(string id, DependencyFlags flags) {}
    }
    public class BaseUnityPlugin
    {
        protected readonly Configuration.ConfigFile Config = new Configuration.ConfigFile();
        protected readonly ManualLogSource Logger = new ManualLogSource();
    }
    public sealed class ManualLogSource
    {
        public void LogInfo(object info) {}
        public void LogWarning(object info) {}
        public void LogError(object info) {}
    }
}

namespace HarmonyLib
{
    public sealed class Harmony
    {
        public Harmony(string id) {}
        public void Patch(MethodInfo method, HarmonyMethod prefix = null, HarmonyMethod postfix = null, HarmonyMethod finalizer = null) {}
        public void UnpatchSelf() {}
    }
    public sealed class HarmonyMethod : Attribute
    {
        public HarmonyMethod(Type type, string name) {}
    }
    public static class AccessTools
    {
        public static Type TypeByName(string name) { return null; }
        public static FieldInfo Field(Type type, string name) { return null; }
        public static PropertyInfo Property(Type type, string name) { return null; }
        public static MethodInfo Method(Type type, string name, Type[] args) { return null; }
    }
}

namespace GameNetcodeStuff
{
    public class PlayerControllerB : UnityEngine.Behaviour
    {
        public bool isPlayerDead;
        public bool isPlayerControlled;
    }
}

public sealed class RadarTarget
{
    public UnityEngine.Transform transform;
}

public sealed class ManualCameraRenderer : UnityEngine.Behaviour
{
    public GameNetcodeStuff.PlayerControllerB targetedPlayer;
    public List<RadarTarget> radarTargets;
    public int targetTransformIndex;
}

public sealed class RadarBoosterItem : UnityEngine.Behaviour {}

public sealed class StartOfRound
{
    public static StartOfRound Instance;
    public GameNetcodeStuff.PlayerControllerB localPlayerController;
    public GameNetcodeStuff.PlayerControllerB[] allPlayerScripts;
    public UnityEngine.Camera spectateCamera;
}

namespace BepInEx.Configuration { public class ConfigEntry<T> { public T Value; } public class ConfigFile { public ConfigEntry<T> Bind<T>(string section, string key, T value, string description) { return new ConfigEntry<T> { Value = value }; } } }

namespace UnityEngine.Rendering
{
    public struct ScriptableRenderContext {}
    public static class RenderPipelineManager
    {
        public static event System.Action<ScriptableRenderContext, UnityEngine.Camera> endCameraRendering;
        public static void Emit(UnityEngine.Camera camera) { if (endCameraRendering != null) endCameraRendering(new ScriptableRenderContext(), camera); }
    }
}

namespace UnityEngine.Rendering { public struct AsyncGPUReadbackRequest { public bool hasError; public T[] GetData<T>() { return new T[0]; } } public static class AsyncGPUReadback { public static void Request(UnityEngine.Texture t, int mip, UnityEngine.TextureFormat format, System.Action<AsyncGPUReadbackRequest> callback) {} } }
