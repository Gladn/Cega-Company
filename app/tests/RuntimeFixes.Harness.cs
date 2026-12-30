// Engine-free regression fixture. Compiles the actual plugin sources with small
// test doubles: it does not load, start or change the installed game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.IO;
using CEGACompany;
using UnityEngine;
using Object = UnityEngine.Object;
using Unity.Netcode;
using LethalLevelLoader;

namespace BepInEx.Logging { public class ManualLogSource { public List<string> Infos=new List<string>();public List<string> Warnings=new List<string>();public List<string> Errors=new List<string>();public void LogInfo(object x){Infos.Add(x.ToString());} public void LogDebug(object x){} public void LogWarning(object x){Warnings.Add(x.ToString());} public void LogError(object x){Errors.Add(x.ToString());} } }
namespace Dissonance {
 public class VoicePlayerState {
  public bool IsSpeaking, IsLocalPlayer, IsLocallyMuted;
  public float Volume = 1f;
 }
 public class DissonanceComms : UnityEngine.Component {
  public bool IsNetworkInitialized = true, IsMuted, IsDeafened;
  public string LocalPlayerName;
  public float RemoteVoiceVolume = 1f;
  public readonly List<VoicePlayerState> Players = new List<VoicePlayerState>();
 }
}
public class ScanNodeProperties : Component { public string headerText; }
namespace BepInEx.Configuration {
 public class ConfigEntry<T> { public T Value; public event EventHandler SettingChanged; public ConfigEntry(T x){Value=x;} }
 public class ConfigDescription { public ConfigDescription(string x, object y){} }
 public class AcceptableValueRange<T> { public AcceptableValueRange(T a,T b){} }
 public class ConfigFile {
  public ConfigFile() {}
  public ConfigFile(string path, bool save) {}
  public bool SaveOnConfigSet;
  public readonly Dictionary<string, object> Settings = new Dictionary<string, object>();
  public ConfigEntry<T> Bind<T>(string section, string key, T value, object description=null) {
   object setting;
   return new ConfigEntry<T>(Settings.TryGetValue(section + "." + key, out setting) ? (T)setting : value);
  }
 }
}
namespace BepInEx {
 public static class Paths { public static string ConfigPath="."; }
 public class BepInPlugin:Attribute { public BepInPlugin(string a,string b,string c){} }
 [AttributeUsage(AttributeTargets.Class,AllowMultiple=true)] public class BepInDependency:Attribute { public enum DependencyFlags {HardDependency,SoftDependency} public BepInDependency(string a,DependencyFlags b){} }
 public class BaseUnityPlugin:UnityEngine.MonoBehaviour {
  public BepInEx.Configuration.ConfigFile Config=new BepInEx.Configuration.ConfigFile();
  public BepInEx.Logging.ManualLogSource Logger=new BepInEx.Logging.ManualLogSource();
 }
}
namespace HarmonyLib {
 public class Harmony {
  public static readonly HashSet<string> Active = new HashSet<string>();
  readonly string id;
  public Harmony(string id){this.id = id;}
  public void UnpatchSelf(){Active.Remove(id);}
  public void Patch(MethodInfo method,HarmonyMethod prefix=null,HarmonyMethod postfix=null,HarmonyMethod transpiler=null,HarmonyMethod finalizer=null,object ilmanipulator=null){Active.Add(id);}
 }
 public class HarmonyMethod { public HarmonyMethod(Type a,string b){} }
 public class HarmonyPriority : Attribute { public HarmonyPriority(int priority) {} }
 public static class Priority { public const int Last = 0; }
 public class CodeInstruction {public List<Label> labels=new List<Label>();public OpCode opcode; public object operand; public CodeInstruction(OpCode c,object o){opcode=c;operand=o;} public bool Calls(MethodInfo m){return object.Equals(operand,m);} }
 public static class AccessTools {
  public static MethodInfo PropertyGetter(Type type, string name){return Property(type,name).GetGetMethod(true);}
  public static MethodInfo EnumeratorMoveNext(MethodInfo method){
   var attr=(System.Runtime.CompilerServices.IteratorStateMachineAttribute)Attribute.GetCustomAttribute(method,typeof(System.Runtime.CompilerServices.IteratorStateMachineAttribute));
   return attr==null ? null : Method(attr.StateMachineType, "MoveNext");
  }
  public static Type TypeByName(string n){return typeof(AccessTools).Assembly.GetType(n);}
  public static FieldInfo Field(Type t,string n){while(t!=null){var f=t.GetField(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static);if(f!=null)return f;t=t.BaseType;}return null;}
  public static MethodInfo Method(Type t,string n,Type[] p=null){return p==null?t.GetMethod(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance):t.GetMethod(n,p);}
  public static MethodInfo DeclaredMethod(Type t,string n,Type[] p=null){var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly;return p==null?t.GetMethod(n,flags):t.GetMethod(n,flags,null,p,null);}
  public static MethodInfo[] GetDeclaredMethods(Type t){return t.GetMethods();}
  public static MethodInfo PropertySetter(Type t,string n){return t.GetProperty(n).GetSetMethod(true);}
  public static PropertyInfo Property(Type t,string n){return t.GetProperty(n,BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);}
 }
}
namespace UnityEngine {
 public class Object {
  public bool destroyed; public string name;
  public int GetInstanceID(){ return GetHashCode(); }
  public static void Destroy(Object o){if(!ReferenceEquals(o,null))o.destroyed=true;}
  public static void DontDestroyOnLoad(Object o){}
  public static bool operator ==(Object a,Object b){return (ReferenceEquals(a,null)||a.destroyed)?(ReferenceEquals(b,null)||b.destroyed):ReferenceEquals(a,b);}
  public static bool operator !=(Object a,Object b){return !(a==b);}
  public override bool Equals(object o){return ReferenceEquals(this,o);} public override int GetHashCode(){return base.GetHashCode();}
  public static Object FindObjectOfType(Type t){return null;} public static Object[] FindObjectsOfType(Type t){return new Object[0];} public static T[] FindObjectsOfType<T>(){return new T[0];}
 }
 public partial class Component:Object {public GameObject gameObject; public Transform transform {get{return gameObject.transform;}} public T GetComponent<T>() where T:Component {return gameObject.GetComponent<T>();} public T[] GetComponentsInChildren<T>() where T:Component {return gameObject.GetComponentsInChildren<T>(false);}}
 public class SkinnedMeshRenderer : Renderer {}
 public class BoxCollider : Component { public bool isTrigger; }
 public partial class GameObject:Object {
  public static List<GameObject> all=new List<GameObject>(); public bool active=true; public Transform transform; public SceneManagement.Scene scene; public string assetBundle, packageId;
  public GameObject(string n){name=n;transform=new Transform {gameObject=this};all.Add(this);}
  public Dictionary<Type,Component> components=new Dictionary<Type,Component>();
  public T AddComponent<T>() where T:Component,new(){var c=new T {gameObject=this};components[typeof(T)]=c;return c;}
  public T GetComponent<T>() where T:Component {foreach(var c in components.Values)if(c is T)return (T)c;return null;}
  public T[] GetComponentsInChildren<T>(bool inactive) where T:Component {var result=new List<T>();foreach(var c in components.Values)if(c is T)result.Add((T)c);return result.ToArray();}
  public static GameObject Find(string p){foreach(var g in all)if(g.name==p && g.active && !g.destroyed)return g;return null;}
 }
 public partial class Transform:Component {public Transform parent; public Dictionary<string,Transform> children=new Dictionary<string,Transform>();public Vector3 position,lossyScale=new Vector3{x=1,y=1,z=1};public bool throwOnParent,syncDuringParent; public int childCount {get{return children.Count;}} public Transform GetChild(int index){int i=0;foreach(var pair in children){if(i==index)return pair.Value;i++;}return null;} public void SetParent(Transform p,bool keep){var n=GetComponent<NetworkObject>();syncDuringParent=n!=null&&n.AutoObjectParentSync;if(throwOnParent)throw new InvalidOperationException("fixture");} public Transform Find(string p){Transform t;return children.TryGetValue(p,out t)?t:null;} }
 public partial class RectTransform:Transform { public Vector3[] corners=new Vector3[4]; public void GetWorldCorners(Vector3[] into){ if(into==null)return; for(int i=0;i<into.Length && i<corners.Length;i++) into[i]=corners[i]; } }
 public struct Vector3 {
  public static float Distance(Vector3 a,Vector3 b){return (float)Math.Sqrt((a-b).sqrMagnitude);}
  public float x,y,z;
  public float sqrMagnitude {get{return x*x+y*y+z*z;}}
  public static Vector3 up {get{return new Vector3{y=1};}}
  public static Vector3 forward {get{return new Vector3{z=1};}}
  public static Vector3 down {get{return new Vector3{y=-1};}}
  public static float Dot(Vector3 a,Vector3 b){return a.x*b.x+a.y*b.y+a.z*b.z;}
  public static Vector3 operator -(Vector3 a){return new Vector3{x=-a.x,y=-a.y,z=-a.z};}
  public static Vector3 operator +(Vector3 a,Vector3 b){return new Vector3{x=a.x+b.x,y=a.y+b.y,z=a.z+b.z};}
  public static Vector3 operator -(Vector3 a,Vector3 b){return new Vector3{x=a.x-b.x,y=a.y-b.y,z=a.z-b.z};}
  public static Vector3 operator *(Vector3 a,float b){return new Vector3{x=a.x*b,y=a.y*b,z=a.z*b};}
 }
 public struct Quaternion {
  public float yaw;
  public static Quaternion LookRotation(Vector3 f,Vector3 up){return new Quaternion{yaw=(float)Math.Atan2(f.x,f.z)};}
  public static Quaternion Inverse(Quaternion q){return new Quaternion{yaw=-q.yaw};}
  public static Quaternion operator *(Quaternion a,Quaternion b){return new Quaternion{yaw=a.yaw+b.yaw};}
  public static Vector3 operator *(Quaternion q,Vector3 v){return new Vector3{x=(float)Math.Cos(q.yaw)*v.x+(float)Math.Sin(q.yaw)*v.z,y=v.y,z=-(float)Math.Sin(q.yaw)*v.x+(float)Math.Cos(q.yaw)*v.z};}
 }
 public enum AudioClipLoadType { DecompressOnLoad, CompressedInMemory, Streaming }
 public enum AudioDataLoadState { Loaded, Unloaded }
 public class AudioClip:Object {
  public float[] pcm = new float[0];
  public int channels = 1, frequency = 48000;
  public int samples { get { return pcm.Length / channels; } }
  public AudioClipLoadType loadType;
  public AudioDataLoadState loadState;
  public static AudioClip Create(string clipName, int lengthSamples, int clipChannels, int clipFrequency, bool stream) {
   AudioClip created = new AudioClip();
   created.name = clipName;
   created.channels = clipChannels;
   created.frequency = clipFrequency;
   created.pcm = new float[Math.Max(0, lengthSamples) * Math.Max(1, clipChannels)];
   created.loadType = AudioClipLoadType.DecompressOnLoad;
   created.loadState = AudioDataLoadState.Loaded;
   return created;
  }
  public bool SetData(float[] data, int offset) {
   if (data == null) return false;
   for (int i = 0; i < data.Length && offset * channels + i < pcm.Length; i++) pcm[offset * channels + i] = data[i];
   return true;
  }
  public bool GetData(float[] buffer, int offset) {
   for (int i = 0; i < buffer.Length; i++) buffer[i] = pcm[(offset * channels + i) % pcm.Length];
   return true;
  }
 }
 public class AudioSource:Behaviour {
  public bool playOnAwake,loop,ignoreListenerPause; public float spatialBlend,volume,pitch,minDistance,maxDistance,dopplerLevel,lastOneShotScale; public AudioRolloffMode rolloffMode;public object outputAudioMixerGroup;public AudioClip clip; bool playing;
  public bool isPlaying {get{if(destroyed)throw new NullReferenceException("Destroyed AudioSource");return playing;}}
  public void Play(){playing=true;} public void Stop(){playing=false;} public void Pause(){playing=false;} public void UnPause(){playing=true;}
  public void PlayOneShot(AudioClip sample){PlayOneShot(sample,1f);}
  public void PlayOneShot(AudioClip sample,float scale){lastOneShotScale=scale;}
 }
 public class AudioListener:Component {public static bool pause;public bool isActiveAndEnabled=true;}
 public static class Time {public static int frameCount;public static float unscaledTime,unscaledDeltaTime,time,realtimeSinceStartup;}
 public static partial class Mathf {public static float MoveTowards(float a,float b,float c){return Math.Abs(b-a)<=c ? b : a+Math.Sign(b-a)*c;}public static float Lerp(float a,float b,float t){return a+(b-a)*Math.Max(0,Math.Min(1,t));}}
 public class WaitForSecondsRealtime {public WaitForSecondsRealtime(float x){} }
 public enum AudioType {MPEG}
 public static partial class Resources {public static List<MenuManager> menus=new List<MenuManager>();public static List<EnemyType> enemies=new List<EnemyType>();public static T[] FindObjectsOfTypeAll<T>(){return typeof(T)==typeof(EnemyType)?(T[])(object)enemies.ToArray():(T[])(object)menus.ToArray();}}
}
namespace TMPro {
 public enum TextOverflowModes { Overflow, Truncate }
 public class TextMeshProUGUI:TMP_Text {
  public float fontSize=18f, preferredHeight;
  public bool enableAutoSizing;
  public TextOverflowModes overflowMode;
  public new UnityEngine.RectTransform rectTransform;
  public void ForceMeshUpdate(bool ignoreActiveState, bool forceTextReparsing) {}
 }
}
namespace UnityEngine.InputSystem {public enum Key {None,F6,F7} public class Button {public bool wasPressedThisFrame;} public class Keyboard {public static Keyboard current;public Button this[Key k]{get{return new Button();}}} }
namespace UnityEngine.SceneManagement {public enum LoadSceneMode {Single} public partial struct Scene {public string name;public GameObject[] roots;public bool IsValid(){return roots!=null;}public bool isLoaded {get{return roots!=null;}} public GameObject[] GetRootGameObjects(){return roots;}} public static class SceneManager {public static Scene active;public static Scene GetActiveScene(){return active;} public static event Action<Scene,LoadSceneMode> sceneLoaded;} }
namespace UnityEngine.Networking {
 public class DownloadHandlerAudioClip {public bool streamAudio;public static AudioClip GetContent(UnityWebRequest x){return new AudioClip();}}
 public class UnityWebRequest:IDisposable {public enum Result {Success} public Result result;public string error;public object downloadHandler=new DownloadHandlerAudioClip();public object SendWebRequest(){return null;}public void Dispose(){} }
 public static class UnityWebRequestMultimedia {public static UnityWebRequest GetAudioClip(string x,AudioType y){return new UnityWebRequest();}}
}
public class MenuManager:Component {}
namespace LethalLevelLoader {
 public class LevelMatchingProperties {public static LevelMatchingProperties Create(ExtendedItem x){return new LevelMatchingProperties();}}
 public class ExtendedItem:Object {public LevelMatchingProperties LevelMatchingProperties;}
}
namespace Unity.Netcode {
 public enum NetworkPrefabOverride {None,Prefab}
 public class NetworkPrefab {public GameObject Prefab;public NetworkPrefabOverride Override;public bool InvalidHash;public bool RejectWrite;public int Writes;public int AcceptWrites=int.MaxValue;uint hash;public uint SourcePrefabGlobalObjectIdHash {get {if(InvalidHash)throw new InvalidOperationException();return hash;}set{Writes++;if(RejectWrite||Writes>AcceptWrites)throw new InvalidOperationException();hash=value;}}}
 public class NetworkPrefabs {public Dictionary<uint,NetworkPrefab> NetworkPrefabOverrideLinks=new Dictionary<uint,NetworkPrefab>();public List<NetworkPrefab> registered=new List<NetworkPrefab>();public IReadOnlyList<NetworkPrefab> Prefabs {get{return registered;}}}
 public class NetworkConfig {public NetworkPrefabs Prefabs=new NetworkPrefabs();}
}
class ContentBase {public ExtendedItem Content;} class ItemConfig:ContentBase {}
class Harness {
 static MethodInfo Method(Type t,string n){return t.GetMethod(n,BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);}
 static void Assert(bool ok,string why){if(!ok)throw new Exception(why);}
 static AudioSource Source(BackgroundMusic p){return (AudioSource)typeof(BackgroundMusic).GetField("source",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(p);}
 static void CheckBackgroundMix(BackgroundMusic plugin) {
  var player = new GameNetcodeStuff.PlayerControllerB();
  var comms = new Dissonance.DissonanceComms();
  var speaker = new Dissonance.VoicePlayerState { IsSpeaking = true };
  comms.Players.Add(speaker);
  var round = new StartOfRound { localPlayerController = player, voiceChatModule = comms };
  var target = Method(typeof(BackgroundMusic), "TargetVolume");
  var update = Method(typeof(BackgroundMusic), "UpdateVoiceGain");
  var args = new object[] { round };
  Func<float> level = () => (float)target.Invoke(plugin, args);
  Assert(Math.Abs(level() - 0.12f) < 0.001f, "Ship/background reference volume changed");
  player.isInsideFactory = true;
  Assert(Math.Abs(level() - 0f) < 0.001f, "Facility background was not silenced");
  player.isPlayerDead = true;
  Assert(Math.Abs(level() - 0f) < 0.001f, "A dead player inside the facility resumed background music");
  player.isPlayerDead = false;
  player.isInHangarShipRoom = true;
  Assert(Math.Abs(level() - 0.12f) < 0.001f, "Facility silence leaked onto ship");
  player.isInHangarShipRoom = false;
  player.isInsideFactory = false;
  Time.unscaledDeltaTime = 0.05f;
  Time.unscaledTime = 5f; update.Invoke(plugin,args);
  float talking = level();
  Assert(talking < 0.12f && talking > 0.05f, "Voice duck attack jumped or did not start");
  speaker.IsSpeaking = false;
  Time.unscaledTime = 5.12f; update.Invoke(plugin,args);
  Assert(level() < talking, "Short pause cut the voice hold");
  Time.unscaledTime = 5.5f; update.Invoke(plugin,args);
  Assert(level() > 0.03f && level() < talking, "Voice release was not slower than attack");
  var speaking = Method(typeof(BackgroundMusic), "HasVoiceChatActivity");
  speaker.IsSpeaking = true; speaker.IsLocallyMuted = true;
  Assert(!(bool)speaking.Invoke(null,new object[]{comms}), "Muted remote speaker triggered ducking");
  speaker.IsLocalPlayer = true; comms.IsMuted = false;
  Assert((bool)speaking.Invoke(null,new object[]{comms}), "Local voice transmission did not trigger ducking");
  comms.IsMuted = true;
  Assert(!(bool)speaking.Invoke(null,new object[]{comms}), "Muted local mic triggered ducking");
  Console.WriteLine("PASS: location mix, voice attack/hold/release and muted speakers.");
 }
 static void CheckCasinoSilence(BackgroundMusic plugin) {
  var flags = BindingFlags.Instance | BindingFlags.NonPublic;
  var box = new LethalCasino.Custom.Jukebox();
  var audio = new AudioSource { volume = 0.18f };
  audio.Play();
  box.powerOn = true;
  box.audioSource = audio;
  typeof(BackgroundMusic).GetField("cachedJukeboxes", flags).SetValue(plugin, new Object[] { box });
  var playing = Method(typeof(BackgroundMusic), "CasinoMusicPlaying");
  var volume = Method(typeof(BackgroundMusic), "TargetVolume");
  Assert((bool)playing.Invoke(plugin, null), "Playing casino jukebox was ignored");
  Assert(Math.Abs((float)volume.Invoke(plugin, new object[] { StartOfRound.Instance })) < 0.001f, "Minecraft music stayed on over the casino");
  box.powerOn = false;
  Assert(!(bool)playing.Invoke(plugin, null), "A stopped casino jukebox still silenced the background");
  Console.WriteLine("PASS: casino music replaces the Minecraft background.");
 }
 static void CheckPhysicsExit() {
  StartOfRound previous = StartOfRound.Instance;
  var round = new StartOfRound();
  StartOfRound.Instance = round;
  var alive = new GameNetcodeStuff.PlayerControllerB();
  var gone = new GameNetcodeStuff.PlayerControllerB();
  Object.Destroy(gone);
  var region = new PlayerPhysicsRegion();
  round.CurrentPlayerPhysicsRegions = new List<PlayerPhysicsRegion> { region };
  round.allPlayerScripts = new[] { alive };
  var method = Method(typeof(PhysicsRegionFix), "KeepDestroyedPlayers");
  Assert((bool)method.Invoke(null, new object[] { region }) && round.CurrentPlayerPhysicsRegions.Count == 1, "A living player skipped physics cleanup");
  round.allPlayerScripts = new[] { alive, gone };
  Assert(!(bool)method.Invoke(null, new object[] { region }) && region.disablePhysicsRegion && round.CurrentPlayerPhysicsRegions.Count == 0, "Destroyed players still ran physics cleanup");
  StartOfRound.Instance = null;
  region.disablePhysicsRegion = false;
  Assert(!(bool)method.Invoke(null, new object[] { region }) && region.disablePhysicsRegion, "Missing round still ran physics cleanup");
  StartOfRound.Instance = previous;
  Console.WriteLine("PASS: closing the game skips destroyed player physics regions.");
 }
 static void CheckFinesRoster() {
  Assert(FinesRoster.Occupied(true, true, false, false), "The local player stays on the fines list");
  Assert(!FinesRoster.Occupied(false, false, false, false), "An empty slot was treated as a player");
  Assert(FinesRoster.Occupied(false, false, false, true), "A dead crewmate was dropped from the fines list");
  Assert(FinesRoster.Occupied(false, false, true, false), "A living crewmate was dropped from the fines list");
  Assert(!FinesRoster.Occupied(false, true, true, true), "A disconnected crewmate stayed on the fines list");
  string report = "1 casualties: -20%\n(0 bodies recovered)\n<color=#CC4444>— Пик безумия —</color>\n<color=#BBBBBB>Glad: 0%</color>\n<color=#FF9933>Player #1: 6%</color>\n<color=#FF9933>Player #10: 6%</color>\n<color=#FF9933>Player #20: 6%</color>";
  string kept = FinesRoster.Filter(report, new[] { "Player #1", "Player #10", "Player #20" });
  Assert(kept.Contains("Glad: 0%") && kept.Contains("Пик безумия") && kept.Contains("casualties") && !kept.Contains("Player #"), "Empty slots stayed on the fines list");
  string alone = FinesRoster.Filter(report, new[] { "Player #1", "Player #10", "Player #20", "Glad" });
  Assert(!alone.Contains("Пик безумия") && !alone.Contains("Peak Insanity") && alone.Contains("bodies recovered") && !alone.Contains("Player #") && !alone.Contains("Glad:"), "An empty crew still showed the insanity header");
  string english = "1 casualties: -20%\n<color=#CC4444>— Peak Insanity —</color>\nPlayer #4: 6%";
  string cleared = FinesRoster.Filter(english, new[] { "Player #4" });
  Assert(!cleared.Contains("Peak Insanity") && cleared.Contains("casualties"), "The English insanity header stayed after the last empty slot");
  Assert(FinesRoster.Filter(report, new string[0]) == report, "A crew with no empty slots was rewritten");
  string prefix = FinesRoster.Filter("Player #10: 6%\nPlayer #1: 6%", new[] { "Player #1" });
  Assert(prefix.Contains("Player #10: 6%") && !prefix.Contains("Player #1:"), "Hiding Player #1 also hid Player #10");
  Console.WriteLine("PASS: fines list keeps the real crew and drops empty slots.");
 }
 static void CheckPatchIsolation() {
  var config = new BepInEx.Configuration.ConfigFile();
  var log = new BepInEx.Logging.ManualLogSource();
  var target = Method(typeof(Harness), "CheckPatchIsolation");
  config.Settings.Add("Traps.PlayerDestination", false);
  bool disabledCalled = false;
  int failedCleanup = 0, activeCleanup = 0;
  string id = RuntimeFixes.PluginId + ".";
  using (var patchSet = new RuntimePatchSet(config, log)) {
   patchSet.Register("Traps", "EnemyTeleport", "fixture", harmony => harmony.Patch(target), () => activeCleanup++);
   patchSet.Register("Traps", "PlayerDestination", "fixture", harmony => disabledCalled = true);
   patchSet.Register("Audio", "Missing", "fixture", harmony => {
    harmony.Patch(target);
    throw new MissingMethodException("fixture target");
   }, () => failedCleanup++);
   patchSet.Register("Audio", "DeathVoice", "fixture", harmony => harmony.Patch(target));
   Assert(!disabledCalled, "Disabled fix resolved its targets");
   Assert(failedCleanup == 1 && activeCleanup == 0 && log.Warnings.Count == 1 &&
    log.Warnings[0].Contains("Audio.Missing"), "Failed fix was not identified and cleaned up");
   Assert(HarmonyLib.Harmony.Active.SetEquals(new[] { id + "Traps.EnemyTeleport", id + "Audio.DeathVoice" }),
    "Failed fix removed an independent patch or retained its own");
  }
  Assert(HarmonyLib.Harmony.Active.Count == 0 && activeCleanup == 1 && failedCleanup == 1,
   "Successful fixes were not cleaned up exactly once");
  Console.WriteLine("PASS: per-fix opt-out, rollback, independent patch owners and cleanup.");
 }
 static void CheckAutoOnlineStartup(){
  var log = new BepInEx.Logging.ManualLogSource();
  var harmony = new HarmonyLib.Harmony("startup-fixture");
  float before = Time.realtimeSinceStartup;
  AutoOnlineStartup.Install(harmony, log);
  try {
   var after = Method(typeof(AutoOnlineStartup), "AfterPanels");
   var flagged = Method(typeof(AutoOnlineStartup), "AfterPanelsWithFlag");
   var first = new PreInitSceneScript();
   flagged.Invoke(null,new object[]{first,false});
   Assert(first.Calls == 0,"Disabled panels must not select Online");
   after.Invoke(null,new object[]{first});
   flagged.Invoke(null,new object[]{first,true});
   Assert(first.Calls == 0,"Selection must wait for stable controls");
   first.Tick();
   Assert(first.Calls == 1 && first.Online,"Overlapping callbacks must select Online once");
   var failed = new PreInitSceneScript { Fail = true };
   after.Invoke(null,new object[]{failed});
   after.Invoke(null,new object[]{failed});
   failed.Tick();
   Assert(failed.Calls == 1 && log.Warnings.Exists(x=>x.Contains("fixture failure")),"Failure must preserve cause and avoid blind retry");
   var next = new PreInitSceneScript();
   after.Invoke(null,new object[]{next});
   next.Tick();
   Assert(next.Calls == 1 && next.Online,"New scene must not inherit previous failure");
   var manual = new PreInitSceneScript();
   Method(typeof(AutoOnlineStartup), "ObserveChoice").Invoke(null,new object[]{manual});
   after.Invoke(null,new object[]{manual});
   manual.Tick();
   Assert(manual.Calls == 0,"Manual selection must not be overridden");
  } finally { harmony.UnpatchSelf(); AutoOnlineStartup.Shutdown(); Time.realtimeSinceStartup = before; }
  Console.WriteLine("PASS: startup selection callback guards and failure diagnostics.");
 }
 static void Main(){
  PacingHarness.Run();
  CheckAutoOnlineStartup();
  CheckPatchIsolation();
  var cart = new GameObject("cart").AddComponent<ScanNodeProperties>();
  cart.headerText = "PAYLOAD CART";
  var other = new GameObject("other").AddComponent<ScanNodeProperties>();
  other.headerText = "SHOVEL";
  var prepareCart = Method(typeof(ScanColliderFix), "PrepareCartNode");
  typeof(ScanColliderFix).GetField("log",BindingFlags.Static|BindingFlags.NonPublic)
   .SetValue(null,new BepInEx.Logging.ManualLogSource());
  prepareCart.Invoke(null,new object[]{cart});
  var trigger = cart.GetComponent<BoxCollider>();
  prepareCart.Invoke(null,new object[]{cart});
  prepareCart.Invoke(null,new object[]{other});
  Assert(trigger != null && trigger.isTrigger && ReferenceEquals(trigger,cart.GetComponent<BoxCollider>()) &&
   other.GetComponent<BoxCollider>() == null,"Cart should get one trigger without affecting other scan nodes");
  var plugin=new BackgroundMusic();var folder=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"Tracks");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"fixture.mp3"),"fixture");
  Method(typeof(BackgroundMusic),"Awake").Invoke(plugin,null);
  var playlist=(IEnumerator)Method(typeof(BackgroundMusic),"Playlist").Invoke(plugin,null);
  Assert(playlist.MoveNext(),"Track load did not yield");Object.Destroy(Source(plugin));
  Assert(playlist.MoveNext()&&Source(plugin).isPlaying,"Destroyed source during load was not recovered");
  var old=Source(plugin);Object.Destroy(old);Assert(playlist.MoveNext()&&Source(plugin)!=old&&Source(plugin).isPlaying,"Destroyed playing source was not recovered");
  Object.Destroy(Source(plugin));Method(typeof(BackgroundMusic),"Update").Invoke(plugin,null);Assert(playlist.MoveNext()&&Source(plugin).isPlaying,"Update recovery failed to restore current clip");
  CheckBackgroundMix(plugin);
  CheckCasinoSilence(plugin);
  CheckPhysicsExit();
  CheckFinesRoster();
  foreach (Type feature in new[] { typeof(SaveMenuFix), typeof(ItemMatchingFix), typeof(PrefabRegistrationFix) }) feature.GetField("log",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,new BepInEx.Logging.ManualLogSource());
  var canvas=new GameObject("Canvas");var hidden=new GameObject("hidden"){active=false};canvas.transform.children["MenuContainer/LobbyHostSettings/FilesPanel/File1"]=hidden.transform;
  var menu=new MenuManager {gameObject=canvas};canvas.scene=new UnityEngine.SceneManagement.Scene {roots=new[]{canvas}};Resources.menus.Add(menu);
  Assert(SaveMenuFix.FindMenuObject("Canvas/MenuContainer/LobbyHostSettings/FilesPanel/File1")==hidden,"Inactive save-panel lookup failed");
  Assert(SaveMenuFix.FindMenuObject("Canvas/Absent")==null,"Unknown menu path must remain missing");
  var cfg=new ItemConfig {Content=new ExtendedItem()};var fix=Method(typeof(ItemMatchingFix),"EnsureMatchingProperties");fix.Invoke(null,new object[]{cfg});Assert(cfg.Content.LevelMatchingProperties!=null,"Missing matching data not created");var existing=cfg.Content.LevelMatchingProperties;fix.Invoke(null,new object[]{cfg});Assert(ReferenceEquals(existing,cfg.Content.LevelMatchingProperties),"Existing matching rules overwritten");
  var prefabs=new NetworkPrefabs();var prefab=new NetworkPrefab {Prefab=new GameObject("door"),SourcePrefabGlobalObjectIdHash=12};prefabs.NetworkPrefabOverrideLinks[12]=prefab;var skip=Method(typeof(PrefabRegistrationFix),"SkipIdenticalPrefab");
  var same=new NetworkPrefab {Prefab=prefab.Prefab,SourcePrefabGlobalObjectIdHash=12};object[] args={prefabs,same,true};Assert(!(bool)skip.Invoke(null,args)&&!(bool)args[2],"Identical prefab should be rejected before duplicate logging");
  var conflict=new NetworkPrefab {Prefab=new GameObject("other"),SourcePrefabGlobalObjectIdHash=12};Assert((bool)skip.Invoke(null,new object[]{prefabs,conflict,true}),"Different prefab conflict must reach original validation");
  var invalid=new NetworkPrefab {Prefab=new GameObject("invalid"),InvalidHash=true};Assert((bool)skip.Invoke(null,new object[]{prefabs,invalid,true}),"Malformed prefab must reach original validation");
  var zero=new NetworkPrefab {Prefab=new GameObject("zero-door"),SourcePrefabGlobalObjectIdHash=0};Assert((bool)skip.Invoke(null,new object[]{prefabs,zero,true})&&zero.SourcePrefabGlobalObjectIdHash!=0,"Zero hash must receive a stable hash");
  var flags=BindingFlags.Static|BindingFlags.NonPublic;var fixLog=(BepInEx.Logging.ManualLogSource)typeof(PrefabRegistrationFix).GetField("log",flags).GetValue(null);fixLog.Infos.Clear();fixLog.Warnings.Clear();fixLog.Errors.Clear();
  typeof(PrefabRegistrationFix).GetField("reported",flags).SetValue(null,new HashSet<string>());typeof(PrefabRegistrationFix).GetField("poisonedHashes",flags).SetValue(null,new HashSet<uint>());typeof(PrefabRegistrationFix).GetField("cohorts",flags).SetValue(null,new Dictionary<uint,List<NetworkPrefab>>());typeof(PrefabRegistrationFix).GetField("lastRestoreFailed",flags).SetValue(null,false);typeof(PrefabRegistrationFix).GetField("registrationSequence",flags).SetValue(null,0);typeof(PrefabRegistrationFix).GetField("zeroHashEntries",flags).SetValue(null,0);typeof(PrefabRegistrationFix).GetField("conflictEntries",flags).SetValue(null,0);typeof(PrefabRegistrationFix).GetField("lastMapKey",flags).SetValue(null,null);
  var fresh=new NetworkPrefabs();var keyObject=new GameObject("KeySpawner");keyObject.AddComponent<NetworkObject>();var key=new NetworkPrefab {Prefab=keyObject,SourcePrefabGlobalObjectIdHash=0};object[] keyArgs={fresh,key,true};Assert((bool)skip.Invoke(null,keyArgs)&&(bool)keyArgs[2]&&key.SourcePrefabGlobalObjectIdHash!=0,"Zero hash must be replaced before registration");
  Assert(fixLog.Warnings.Exists(w=>w.Contains("stable network hash")&&w.Contains("KeySpawner")&&w.Contains("net=1")&&w.Contains("scene=")&&w.Contains("caller=")),"Zero hash was not described");
  fresh.NetworkPrefabOverrideLinks[key.SourcePrefabGlobalObjectIdHash]=key;fresh.registered.Add(key);var nut=new NetworkPrefab {Prefab=new GameObject("NutcrackerSpawnerPrefab"),SourcePrefabGlobalObjectIdHash=0};object[] nutArgs={fresh,nut,true};Assert((bool)skip.Invoke(null,nutArgs)&&(bool)nutArgs[2]&&nut.SourcePrefabGlobalObjectIdHash!=0&&nut.SourcePrefabGlobalObjectIdHash!=key.SourcePrefabGlobalObjectIdHash,"Different zero hashes must not stay on one key");
  var doorA=new GameObject("Loungedoor");var doorB=new GameObject("Loungedoor");var copies=new NetworkPrefabs();var firstDoor=new NetworkPrefab {Prefab=doorA,SourcePrefabGlobalObjectIdHash=188745222};copies.NetworkPrefabOverrideLinks[188745222]=firstDoor;copies.registered.Add(firstDoor);var secondDoor=new NetworkPrefab {Prefab=doorB,SourcePrefabGlobalObjectIdHash=188745222};object[] copyArgs={copies,secondDoor,true};Assert((bool)skip.Invoke(null,copyArgs)&&(bool)copyArgs[2]&&firstDoor.SourcePrefabGlobalObjectIdHash==188745222&&secondDoor.SourcePrefabGlobalObjectIdHash==188745222,"Identical copy must not have its hash rewritten");
  Assert(fixLog.Errors.Exists(e=>e.Contains("identical-copy")&&e.Contains("188745222")),"Identical prefab copies were not identified");
  var ordered=new List<NetworkPrefab>{firstDoor,key};var swapped=new List<NetworkPrefab>{key,firstDoor};var hashOf=(System.Func<IReadOnlyList<NetworkPrefab>,ulong>)(list=> (ulong)Method(typeof(PrefabRegistrationFix),"ComputeNetworkMapHash").Invoke(null,new object[]{list}));ulong mapA=hashOf(ordered);Assert(mapA==hashOf(ordered)&&mapA!=hashOf(swapped),"Network prefab map hash is not stable or ignores order");
  var canonicalOf=(System.Func<IReadOnlyList<NetworkPrefab>,ulong>)(list=> (ulong)Method(typeof(PrefabRegistrationFix),"ComputeCanonicalMapHash").Invoke(null,new object[]{list}));Assert(canonicalOf(ordered)==canonicalOf(swapped),"Canonical map hash changed with prefab order");
  var alphaGo=new GameObject("alpha-loot");var betaGo=new GameObject("beta-loot");var stableHash=typeof(PrefabRegistrationFix).GetMethod("StableHash",flags);uint alphaStable=(uint)stableHash.Invoke(null,new object[]{alphaGo});uint betaStable=(uint)stableHash.Invoke(null,new object[]{betaGo});
  var plannedList=new NetworkPrefabs();var third=new NetworkPrefab{Prefab=new GameObject("third-loot"),SourcePrefabGlobalObjectIdHash=alphaStable};plannedList.NetworkPrefabOverrideLinks[alphaStable]=third;if(betaStable!=alphaStable)plannedList.NetworkPrefabOverrideLinks[betaStable]=third;
  var plan=typeof(PrefabRegistrationFix).GetMethod("TryPlanPair",flags);object[] forward={plannedList,new NetworkPrefab{Prefab=alphaGo,SourcePrefabGlobalObjectIdHash=12},new NetworkPrefab{Prefab=betaGo,SourcePrefabGlobalObjectIdHash=12},0u,0u};object[] reverse={plannedList,forward[2],forward[1],0u,0u};
  Assert((bool)plan.Invoke(null,forward)&&(bool)plan.Invoke(null,reverse)&&(uint)forward[3]==(uint)reverse[4]&&(uint)forward[4]==(uint)reverse[3]&&(uint)forward[3]!=(uint)forward[4]&&(uint)forward[3]!=alphaStable&&!plannedList.NetworkPrefabOverrideLinks.ContainsKey((uint)forward[3]),"Conflicting hashes are still order-dependent or collide");
  var rollback=new NetworkPrefabs();var kept=new NetworkPrefab{Prefab=new GameObject("aaa-kept"),SourcePrefabGlobalObjectIdHash=12};rollback.NetworkPrefabOverrideLinks[12]=kept;var blockedWrite=new NetworkPrefab{Prefab=new GameObject("zzz-blocked"),SourcePrefabGlobalObjectIdHash=12,RejectWrite=true};kept.Writes=0;blockedWrite.Writes=0;
  Assert((bool)skip.Invoke(null,new object[]{rollback,blockedWrite,true})&&kept.Writes==2&&blockedWrite.Writes==1&&kept.SourcePrefabGlobalObjectIdHash==12&&blockedWrite.SourcePrefabGlobalObjectIdHash==12&&rollback.NetworkPrefabOverrideLinks.ContainsKey(12)&&ReferenceEquals(rollback.NetworkPrefabOverrideLinks[12],kept)&&rollback.NetworkPrefabOverrideLinks.Count==1,"Failed hash retarget did not restore the first prefab");
  string[][] orders=new string[][]{new[]{"alpha","bravo","charlie"},new[]{"charlie","bravo","alpha"},new[]{"bravo","alpha","charlie"},new[]{"alpha","charlie","bravo"}};
  string expectedMap=null;
  foreach(string[] order in orders){
    typeof(PrefabRegistrationFix).GetField("reported",flags).SetValue(null,new HashSet<string>());typeof(PrefabRegistrationFix).GetField("poisonedHashes",flags).SetValue(null,new HashSet<uint>());typeof(PrefabRegistrationFix).GetField("cohorts",flags).SetValue(null,new Dictionary<uint,List<NetworkPrefab>>());
    var list=new NetworkPrefabs();var made=new List<NetworkPrefab>();var first=new NetworkPrefab{Prefab=new GameObject(order[0]),SourcePrefabGlobalObjectIdHash=44};list.NetworkPrefabOverrideLinks[44]=first;made.Add(first);
    for(int i=1;i<order.Length;i++){var next=new NetworkPrefab{Prefab=new GameObject(order[i]),SourcePrefabGlobalObjectIdHash=44};made.Add(next);Assert((bool)skip.Invoke(null,new object[]{list,next,true}),"Cohort registration did not reach validation");
     list.NetworkPrefabOverrideLinks.Add(next.SourcePrefabGlobalObjectIdHash,next);
    }
    var lines=new List<string>();foreach(var entry in made)lines.Add(entry.Prefab.name+"="+entry.SourcePrefabGlobalObjectIdHash);lines.Sort(StringComparer.Ordinal);string map=string.Join(";",lines.ToArray());
    if(expectedMap==null)expectedMap=map;else Assert(map==expectedMap,"Prefab hash map changed with registration order: "+map);
  }
  typeof(PrefabRegistrationFix).GetField("reported",flags).SetValue(null,new HashSet<string>());typeof(PrefabRegistrationFix).GetField("poisonedHashes",flags).SetValue(null,new HashSet<uint>());typeof(PrefabRegistrationFix).GetField("cohorts",flags).SetValue(null,new Dictionary<uint,List<NetworkPrefab>>());fixLog.Warnings.Clear();
  var broken=new NetworkPrefabs();var owner=new NetworkPrefab{Prefab=new GameObject("aaa-owner"),SourcePrefabGlobalObjectIdHash=77};broken.NetworkPrefabOverrideLinks[77]=owner;var stopper=new NetworkPrefab{Prefab=new GameObject("zzz-stop"),SourcePrefabGlobalObjectIdHash=77,RejectWrite=true};owner.Writes=0;owner.AcceptWrites=1;stopper.Writes=0;
  Assert((bool)skip.Invoke(null,new object[]{broken,stopper,true})&&owner.Writes==2&&owner.SourcePrefabGlobalObjectIdHash!=77,"Failed restore still reported the original hash");
  foreach(var pair in broken.NetworkPrefabOverrideLinks)Assert(!(ReferenceEquals(pair.Value,owner)&&pair.Key!=owner.SourcePrefabGlobalObjectIdHash),"Dictionary key survived a failed hash restore");
  Assert(fixLog.Warnings.Exists(w=>w.Contains("Critical")),"Failed hash restore was not logged");
  var bare=new GameObject("boxed");var packed=new GameObject("boxed"){packageId="other.pack"};var child=new GameObject("leaf");packed.transform.children["leaf"]=child.transform;
  var identify=typeof(PrefabRegistrationFix).GetMethod("Identity",flags);
  Assert((string)identify.Invoke(null,new object[]{bare})!=(string)identify.Invoke(null,new object[]{packed}),"Hierarchy and package id were ignored");
  fixLog.Infos.Clear(); // Count only the two map snapshots after registration.
  NetworkManager.Singleton=new NetworkManager {IsServer=true,NetworkConfig=new NetworkConfig{Prefabs=copies}};var round=new RoundManager {currentLevel=new SelectableLevel{PlanetName="Experimentation"}};Method(typeof(PrefabRegistrationFix),"LogLevelNetworkMap").Invoke(null,new object[]{round,58088356,7});Method(typeof(PrefabRegistrationFix),"LogLevelNetworkMap").Invoke(null,new object[]{round,58088356,7});Assert(fixLog.Infos.Count==1&&fixLog.Infos[0].Contains("phase=landing")&&fixLog.Infos[0].Contains("role=host")&&fixLog.Infos[0].Contains("seed=58088356")&&fixLog.Infos[0].Contains("mapHash=")&&fixLog.Infos[0].Contains("zeroHashes=")&&fixLog.Infos[0].Contains("collisions="),"Landing snapshot missing or duplicated");
  var ship=new StartOfRound {currentLevel=new SelectableLevel{PlanetName="Company"},currentLevelID=3};Method(typeof(PrefabRegistrationFix),"LogLobbyNetworkMap").Invoke(null,new object[]{ship});Assert(fixLog.Infos.Count==2&&fixLog.Infos[1].Contains("phase=lobby")&&fixLog.Infos[1].Contains("seed=0")&&fixLog.Infos[1].Contains("Company"),"Lobby snapshot missing");
  var call=new HarmonyLib.CodeInstruction(OpCodes.Call,typeof(GameObject).GetMethod("Find"));var untouched=new HarmonyLib.CodeInstruction(OpCodes.Nop,null);
  var instructions=(IEnumerable<HarmonyLib.CodeInstruction>)Method(typeof(SaveMenuFix),"FindInactiveMenuObjects").Invoke(null,new object[]{new[]{call,untouched}});foreach(var i in instructions){}
  Assert(((MethodInfo)call.operand).Name=="FindMenuObject"&&untouched.opcode==OpCodes.Nop,"Transpiler changed unrelated instruction");
  Console.WriteLine("PASS: actual plugin sources: audio destruction during loading/playback/update, inactive menu lookup, matching-rule preservation, duplicate versus conflicting prefab and targeted transpiler.");
  GameplayHarness.Run();
  CrewAppearanceHarness.Run();
 }
}

// Reflection fixture; Harmony test doubles do not execute actual patches.
public class PreInitSceneScript : MonoBehaviour {
 public void Start() { }
 public PreInitSceneScript(){
  gameObject=new GameObject("Launch");
  gameObject.scene=new UnityEngine.SceneManagement.Scene {roots=new[]{gameObject}};
  var button=gameObject.AddComponent<UnityEngine.UI.Button>();
  button.name="Online"; button.onClick.owner=this;
 }
 public void Tick(){
  if(LastCoroutine==null)return;
  for(int i=0;i<20;i++){Time.realtimeSinceStartup+=.25f;if(!LastCoroutine.MoveNext())break;}
 }
 public int Calls; public bool Online, Fail;
 public void SetLaunchPanelsEnabled() {}
 public void SetLaunchPanelsEnabled(bool enabled) {}
 public void ChooseLaunchOption(bool online) { Calls++; Online=online; if(Fail) throw new InvalidOperationException("fixture failure"); gameObject.SetActive(false); }
}
