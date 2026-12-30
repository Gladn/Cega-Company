using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using CEGACompany;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using Object=UnityEngine.Object;

namespace UnityEngine {
 public class Behaviour:Component {public bool isActiveAndEnabled {get{return enabled && gameObject!=null && gameObject.activeInHierarchy;}} public bool enabled {get;set;} public Behaviour(){enabled=true;}}
 public class MonoBehaviour:Behaviour {public IEnumerator LastCoroutine;public Coroutine StartCoroutine(IEnumerator x){LastCoroutine=x;return new Coroutine();} public void StopCoroutine(Coroutine c){LastCoroutine=null;} public void StopAllCoroutines(){} }
 public class Camera:Behaviour {}
 public class Collider:Component {public Component Parent;public T GetComponentInParent<T>() where T:Component {return Parent as T;}}
 public enum QueryTriggerInteraction { Ignore }
 public struct RaycastHit {public Vector3 point,normal;}
 public static class Physics {
  public static bool Floor=true,Blocked;
  public static bool Raycast(Vector3 origin,Vector3 dir,out RaycastHit hit,float range,int mask,QueryTriggerInteraction query){hit=new RaycastHit{point=origin-Vector3.up*0.4f,normal=Vector3.up};return Floor;}
  public static bool CheckCapsule(Vector3 a,Vector3 b,float radius,int mask,QueryTriggerInteraction query){return Blocked||a.x>3;}
 }
 public class Renderer:Behaviour {} public class MeshRenderer:Renderer {} public class Light:Behaviour {} public enum AudioRolloffMode {Linear} public class Material:Object {}
 public static class Random {public static float value;public static float Range(float a,float b){return a;}public static int Range(int a,int b){return a;}}
 public class ParticleSystem:Component {public bool isPlaying;public float speed;public void Stop(){isPlaying=false;}public void Play(){isPlaying=true;} public MainModule main {get{return new MainModule(this);}}public struct MainModule {ParticleSystem p;public MainModule(ParticleSystem p){this.p=p;}public float simulationSpeed {get{return p.speed;}set{p.speed=value;}}} }
 public enum LogType {Error,Warning,Log}
 public static class Application {public static event Action<string,string,LogType> logMessageReceived;}
}
namespace Unity.Netcode {
 public enum Stage {Send,Execute}
 public class NetworkBehaviour:MonoBehaviour {public ulong NetworkObjectId;public bool IsServer,IsSpawned=true;public Stage __rpc_exec_stage;}
 public class NetworkManager {
  public bool IsHost {get;set;}
  public event System.Action<ulong> OnClientConnectedCallback,OnClientDisconnectCallback;public static NetworkManager Singleton;public ulong LocalClientId;public bool IsServer,IsListening;public NetworkConfig NetworkConfig=new NetworkConfig();}
 public class NetworkObject:Component {public bool IsSpawned=true,AutoObjectParentSync=true;}
 public class NetworkVariable<T> {T value;public bool AllowWrite=true;public int Writes;public NetworkVariable(T x){value=x;}public T Value {get{return value;}set{if(!AllowWrite)throw new Exception("Client wrote server variable");this.value=value;Writes++;}}public void Receive(T x){value=x;}}
}
namespace GameNetcodeStuff {
 public class PlayerControllerB:NetworkBehaviour {
  public GrabbableObject currentlyHeldObjectServer;
  public bool isPlayerDead,isPlayerControlled=true,disconnectedMidGame,isInsideFactory,isInHangarShipRoom;
  public int currentSuitID;
  public string playerUsername;
  public ulong playerClientId, actualClientId;
  public Component deadBody;
  public AudioSource currentVoiceChatAudioSource;
  public Renderer thisPlayerModel,thisPlayerModelLOD1,thisPlayerModelLOD2,thisPlayerModelArms;
  public AudioSource movementAudio;public Transform headCostumeContainer,lowerTorsoCostumeContainer,headCostumeContainerLocal;
  public GrabbableObject[] ItemSlots;
 }
}
public class GrabbableObject:NetworkBehaviour {public bool isHeld,isInShipRoom;}
public class FlowermanAI:EnemyAI {}
public class EnemyAI:NetworkBehaviour {public bool movingTowardsTargetPlayer;public AudioSource creatureVoice;public bool isEnemyDead;public UnityEngine.AI.NavMeshAgent agent;}
public class MaskedPlayerEnemy:EnemyAI {
 public GameObject[] maskTypes;
 public MeshRenderer[] maskEyesGlow,meshRenderers;
 public SkinnedMeshRenderer[] skinnedMeshRenderers;
 public Light maskEyesGlowLight;
 public PlayerControllerB mimickingPlayer;
 public int Suit, SuitWrites;
 public void SetSuit(int suit) { Suit=suit; SuitWrites++; }
 public void Start() {}
 public void Update() {}
}
public class EnemyAICollisionDetect:Component {public EnemyAI mainScript;}
namespace UnityEngine.AI {
 public class NavMeshAgent:Behaviour {public new bool isActiveAndEnabled=true;public int agentTypeID,areaMask=-1;}
 public struct NavMeshQueryFilter {public int agentTypeID,areaMask;}
 public struct NavMeshHit {public Vector3 position;}
 public static class NavMesh {public const int AllAreas=-1;public static bool Found;public static bool SamplePosition(Vector3 p,out NavMeshHit hit,float radius,NavMeshQueryFilter filter){hit=new NavMeshHit{position=p};return Found;} public static bool SamplePosition(Vector3 p,out NavMeshHit hit,float radius,int mask){return SamplePosition(p,out hit,radius,new NavMeshQueryFilter());}}
}
public class EnemyType:Object {public string enemyName;public int MaxCount;public float PowerLevel;}
public class SpawnableEnemyWithRarity {public EnemyType enemyType;public int rarity;public SpawnableEnemyWithRarity(){}public SpawnableEnemyWithRarity(EnemyType e,int r){enemyType=e;rarity=r;} }
public enum LevelWeatherType {None, Eclipsed}
public class SelectableLevel:Object {public string PlanetName, riskLevel;public LevelWeatherType currentWeather;public bool spawnEnemiesAndScrap=true;public List<SpawnableEnemyWithRarity> Enemies=new List<SpawnableEnemyWithRarity>();}
public partial class RoundManager:NetworkBehaviour {public static RoundManager Instance;public SelectableLevel currentLevel;public GameObject mapPropsContainer;public GameObject[] insideAINodes;public void GenerateNewFloor(){} }
public class PlayerPhysicsRegion:MonoBehaviour {public Transform physicsTransform;public bool disablePhysicsRegion;}
public class StartOfRound:NetworkBehaviour {public object playerTeleportedEvent;public static StartOfRound Instance;public bool inShipPhase,shipHasLanded,isChallengeFile;public int collidersRoomMaskDefaultAndPlayers,currentLevelID=-1,randomMapSeed;public SelectableLevel currentLevel;public PlayerControllerB[] allPlayerScripts;public PlayerControllerB localPlayerController;public Camera spectateCamera;public UnlockableList unlockablesList;public GameObject audioListener;public Dissonance.DissonanceComms voiceChatModule;public System.Collections.Generic.List<PlayerPhysicsRegion> CurrentPlayerPhysicsRegions;}
public class UnlockableList {public List<object> unlockables=new List<object>();}
public class GameNetworkManager:Object {public static GameNetworkManager Instance;public PlayerControllerB localPlayerController;}
public class TimeOfDay:Object {public static TimeOfDay Instance; public float lengthOfHours, currentDayTime;}
public class EnemyVent:NetworkBehaviour {public RoundManager roundManager;public bool occupied;public EnemyType enemyType;public float spawnTime;}
public class Meteor {public int phase;public GameObject meteorObject,distantSprite;public ParticleSystem fireParticle,fireParticle2;}
public class MeteorShowers:NetworkBehaviour {public List<Meteor> meteors=new List<Meteor>();}
public class EndOfGameStatUIElements { public TMPro.TextMeshProUGUI penaltyAddition, penaltyTotal; }
public class HUDManager:MonoBehaviour {public static HUDManager Instance; public EndOfGameStatUIElements statsUIElements; public void ApplyPenalty(int playersDead, int bodiesInsured){}}
public class SoundManager:MonoBehaviour {public static SoundManager Instance;}
public class UnlockableSuit:NetworkBehaviour {public int suitID;public static int Applied;public static void SwitchSuitForPlayer(PlayerControllerB p,int id,bool audio){Applied++;}}
public class StormyWeather:MonoBehaviour {public int Calls;public void SwitchCamera(Camera c){Calls++;}}
class FuelFixture:NetworkBehaviour {
 public NetworkVariable<float> currentTime=new NetworkVariable<float>(120),currentEffectTime=new NetworkVariable<float>(140),startingEffectTime=new NetworkVariable<float>(140);
 public NetworkVariable<bool> activated=new NetworkVariable<bool>(true),defusalActive=new NetworkVariable<bool>(true);
 public AudioSource FireSound=new AudioSource();public ParticleSystem FireEffect=new ParticleSystem(),WildFireEffect=new ParticleSystem();
}
class ExtractionFixture {public GrabbableObject prop;public AudioSource audio;public static Dictionary<string,AudioClip[]> clipDict=new Dictionary<string,AudioClip[]>();public void PlayAudioClientRpc(int index,string category){} }
class EmoteFixture {public static bool isPerformingEmote;public static Camera gameplayCamera,emoteCamera;public static Transform container,emoteCameraPivot;public static Transform localPlayerCameraContainer {get{return container;}} }

static class GameplayHarness {
 static readonly Type[] Features = { typeof(FuelCylinderFix), typeof(EnemyVentFix), typeof(MeteorFix),
  typeof(ScanFix), typeof(ExtractionAudioFix), typeof(PickupParentFix), typeof(SuitSyncFix),
  typeof(SpectatorCameraFix), typeof(EmoteCameraFix), typeof(OwnershipDiagnostics), typeof(DeathVoiceFix) };
 const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
 static MethodInfo M(string n){
  foreach (Type feature in Features) {
   MethodInfo method = feature.GetMethod(n, StaticPrivate);
   if (method != null) return method;
  }
  throw new MissingMethodException(n);
 }
 static object Call(string n,params object[] a){return M(n).Invoke(null,a);}
 static void Set(string n,object x){
  foreach (Type feature in Features) {
   FieldInfo field = feature.GetField(n, StaticPrivate);
   if (field == null) continue;
   field.SetValue(null, x);
   return;
  }
  throw new MissingFieldException(n);
 }
 static void Assert(bool b,string s){if(!b)throw new Exception(s);}
 static void Ready(){
  var player=new PlayerControllerB {thisPlayerModel=new Renderer(),thisPlayerModelLOD1=new Renderer(),thisPlayerModelLOD2=new Renderer(),thisPlayerModelArms=new Renderer(),movementAudio=new AudioSource(),headCostumeContainer=new Transform(),lowerTorsoCostumeContainer=new Transform(),headCostumeContainerLocal=new Transform(),ItemSlots=new GrabbableObject[0]};
  RoundManager.Instance=new RoundManager {currentLevel=new SelectableLevel(),mapPropsContainer=new GameObject("props")};
  StartOfRound.Instance=new StartOfRound {audioListener=new GameObject("listener"),allPlayerScripts=new[]{player},unlockablesList=new UnlockableList()};StartOfRound.Instance.unlockablesList.unlockables.Add(new object());
  GameNetworkManager.Instance=new GameNetworkManager {localPlayerController=new PlayerControllerB()};TimeOfDay.Instance=new TimeOfDay();
 }
 public static void Run(){
  FixLog.Initialize(new BepInEx.Logging.ManualLogSource());RpcExecution.Validate();
  string[] bindings={"fuelTime","fuelCurrentEffect","fuelStartingEffect","fuelDefusal","fuelSound","fuelFire","fuelWild","fuelActive"};string[] fields={"currentTime","currentEffectTime","startingEffectTime","defusalActive","FireSound","FireEffect","WildFireEffect","activated"};
  for(int i=0;i<bindings.Length;i++)Set(bindings[i],typeof(FuelFixture).GetField(fields[i]));
  var client=new FuelFixture();client.currentEffectTime.AllowWrite=client.startingEffectTime.AllowWrite=client.currentTime.AllowWrite=false;
  var pitch=(IEnumerator)Call("FuelPitch",client);Assert(pitch.MoveNext()&&pitch.MoveNext(),"Fuel pitch failed");Assert(client.currentEffectTime.Writes==0&&client.startingEffectTime.Writes==0&&client.FireSound.pitch>1,"Client effect wrote server timer");
  client.currentTime.Receive(2);Assert(pitch.MoveNext()&&client.WildFireEffect.isPlaying,"Final local fuel effect missing");client.activated.Receive(false);Assert(!pitch.MoveNext(),"Deactivated fuel effect continued");
  var delayed=new FuelFixture();delayed.activated.Receive(false);delayed.currentTime.Receive(0);delayed.currentEffectTime.AllowWrite=false;var delayedPitch=(IEnumerator)Call("FuelPitch",delayed);delayedPitch.MoveNext();Assert(delayedPitch.MoveNext(),"Delayed replicated state was not awaited");delayed.activated.Receive(true);delayed.currentTime.Receive(100);Assert(delayedPitch.MoveNext()&&delayed.FireSound.pitch>1&&delayed.currentEffectTime.Writes==0,"Replicated fuel state did not resume local effects");
  var server=new FuelFixture {IsServer=true};pitch=(IEnumerator)Call("FuelPitch",server);pitch.MoveNext();pitch.MoveNext();pitch.MoveNext();Assert(server.currentEffectTime.Writes==1&&server.currentEffectTime.Value==120,"Server fuel timer wrong or rewritten every frame");
  NetworkManager.Singleton=new NetworkManager {IsServer=false};var defusal=new NetworkVariable<bool>(true){AllowWrite=false};Call("WriteServerDefusal",defusal,false);Assert(defusal.Value&&defusal.Writes==0,"Client defusal write allowed");
  NetworkManager.Singleton.IsServer=true;defusal.AllowWrite=true;Call("WriteServerDefusal",defusal,false);Assert(!defusal.Value,"Server defusal not applied");
  var mt=typeof(MimicBalance);foreach(var p in new[]{"addNaturalMasked","maskedWeight","naturalLimit"}){var f=mt.GetField(p,BindingFlags.NonPublic|BindingFlags.Static);f.SetValue(null,p=="addNaturalMasked"?(object)new ConfigEntry<bool>(true):(object)new ConfigEntry<int>(p=="maskedWeight"?12:2));}
  Resources.enemies.Clear();Resources.enemies.Add(new EnemyType {enemyName="Masked"});var host=new RoundManager {IsServer=true,currentLevel=new SelectableLevel()};var peer=new RoundManager {IsServer=false,currentLevel=new SelectableLevel()};var prepare=mt.GetMethod("PrepareMaskedSpawns",BindingFlags.NonPublic|BindingFlags.Static);prepare.Invoke(null,new object[]{host});prepare.Invoke(null,new object[]{peer});prepare.Invoke(null,new object[]{peer});Assert(host.currentLevel.Enemies.Count==1&&peer.currentLevel.Enemies.Count==1&&peer.currentLevel.Enemies[0].enemyType==host.currentLevel.Enemies[0].enemyType,"Host/client enemy tables diverged or duplicated entries");
  Ready();RoundManager.Instance.currentLevel=host.currentLevel;var vent=new EnemyVent {__rpc_exec_stage=Stage.Send};Assert((bool)Call("ValidVentMessage",vent,999),"Host broadcast blocked");vent.__rpc_exec_stage=Stage.Execute;Assert(!(bool)Call("ValidVentMessage",vent,999)&&(bool)Call("ValidVentMessage",vent,0),"Vent bounds guard incorrect");
  var meteor=new Meteor {phase=1,meteorObject=new GameObject("meteor"),fireParticle=new ParticleSystem(),fireParticle2=new ParticleSystem()};Assert((bool)Call("ValidMeteor",meteor),"Healthy meteor disabled");Object.Destroy(meteor.meteorObject);Assert(!(bool)Call("ValidMeteor",meteor)&&meteor.phase==4,"Destroyed meteor not retired");var showers=new MeteorShowers();showers.meteors.Add(meteor);Call("PrepareMeteorFrame",showers);Assert(showers.meteors.Count==0,"Stale meteor not removed safely before iteration");
  object[] scan={new HUDManager(),true};GameNetworkManager.Instance=null;Assert(!(bool)M("CanScanSafely").Invoke(null,scan)&&!(bool)scan[1],"Scanner accessed missing local player");Ready();
  Set("extractionProp",typeof(ExtractionFixture).GetField("prop"));Set("extractionClips",typeof(ExtractionFixture).GetField("clipDict"));Set("extractionAudio",typeof(ExtractionFixture).GetField("audio"));
  var extraction=new ExtractionFixture {prop=new GrabbableObject {isHeld=true},audio=new AudioSource()};ExtractionFixture.clipDict["held"]=new[]{new AudioClip(),new AudioClip(),new AudioClip()};ExtractionFixture.clipDict["lost"]=new[]{new AudioClip()};Assert((string)Call("ExtractionSoundType",extraction)=="held"&&(bool)Call("ValidExtractionAudio",extraction,2,"held")&&!(bool)Call("ValidExtractionAudio",extraction,2,"lost"),"Extraction sound category/index mismatch");extraction.prop.isHeld=false;extraction.prop.isInShipRoom=true;Assert((string)Call("ExtractionSoundType",extraction)=="safe","Safe extraction category lost");
  var item=new GameObject("item");var net=item.AddComponent<NetworkObject>();var grab=item.AddComponent<GrabbableObject>();Call("SetLocalItemParent",item.transform,new Transform(),true);Assert(!item.transform.syncDuringParent&&net.AutoObjectParentSync,"Local parenting did not isolate/restore sync");item.transform.throwOnParent=true;try{Call("SetLocalItemParent",item.transform,new Transform(),true);}catch(TargetInvocationException){}Assert(net.AutoObjectParentSync,"Sync flag not restored after failure");item.transform.throwOnParent=false;grab.IsServer=true;Call("SetLocalItemParent",item.transform,new Transform(),true);Assert(item.transform.syncDuringParent,"Server parenting bypassed authority");
  var suit=new UnlockableSuit {__rpc_exec_stage=Stage.Execute};GameNetworkManager.Instance.localPlayerController=null;Assert(!(bool)Call("SuitReadyOrDefer",suit,0)&&suit.LastCoroutine!=null,"Early suit message was not queued");GameNetworkManager.Instance.localPlayerController=new PlayerControllerB();Assert(!suit.LastCoroutine.MoveNext()&&UnlockableSuit.Applied==1,"Deferred suit was not applied when player became ready");UnlockableSuit.Applied=0;var suitA=new UnlockableSuit{__rpc_exec_stage=Stage.Execute};var suitB=new UnlockableSuit{__rpc_exec_stage=Stage.Execute};GameNetworkManager.Instance.localPlayerController=null;Assert(!(bool)Call("SuitReadyOrDefer",suitA,0),"First suit was not deferred");Assert(!(bool)Call("SuitReadyOrDefer",suitB,0),"Replacement suit was not deferred");GameNetworkManager.Instance.localPlayerController=new PlayerControllerB();Assert(!suitA.LastCoroutine.MoveNext(),"The replaced suit still ran");Assert(!suitB.LastCoroutine.MoveNext()&&UnlockableSuit.Applied==1,"The latest suit was not the only one applied");
  var camera=new Camera();Call("SetCameraEnabled",null,false);var weather=new StormyWeather();Call("SwitchWeatherCamera",null,camera);Call("SwitchWeatherCamera",weather,camera);Assert(weather.Calls==1,"Weather camera cleanup guard incorrect");
  Set("emoteType",typeof(EmoteFixture));EmoteFixture.isPerformingEmote=true;EmoteFixture.emoteCamera=new Camera();StartOfRound.Instance=null;Assert(!(bool)Call("CanStopEmote")&&!EmoteFixture.isPerformingEmote&&!EmoteFixture.emoteCamera.enabled,"Emote teardown left state/camera active");
  Ready();GameNetworkManager.Instance.localPlayerController=StartOfRound.Instance.allPlayerScripts[0];EmoteFixture.gameplayCamera=new Camera();EmoteFixture.container=new Transform();EmoteFixture.emoteCameraPivot=new Transform();Assert((bool)Call("CanStopEmote"),"Healthy emote stop or property-backed camera was blocked");
  var setter=AccessTools.PropertySetter(typeof(NetworkVariable<bool>),"Value");var code=new CodeInstruction(OpCodes.Callvirt,setter);foreach(var i in (IEnumerable<CodeInstruction>)Call("GuardDefusalWrite",(object)new[]{code})){}Assert(((MethodInfo)code.operand).Name=="WriteServerDefusal","Defusal setter was not scoped to authority helper");
  bool changed=false;try{foreach(var i in (IEnumerable<CodeInstruction>)Call("GuardDefusalWrite",(object)new CodeInstruction[0])){}}catch(InvalidProgramException){changed=true;}Assert(changed,"Unknown defusal code must fail instead of silently applying a partial fix");
  var method=typeof(Transform).GetMethod("SetParent");var a=new CodeInstruction(OpCodes.Callvirt,method);var b=new CodeInstruction(OpCodes.Callvirt,method);foreach(var i in (IEnumerable<CodeInstruction>)Call("LocalPickupParenting",(object)new[]{a,b})){}Assert(((MethodInfo)a.operand).Name=="SetLocalItemParent"&&((MethodInfo)b.operand).Name=="SetLocalItemParent","Pickup transpiler missed an expected site");
  var e1=new CodeInstruction(OpCodes.Callvirt,AccessTools.PropertySetter(typeof(Behaviour),"enabled"));var e2=new CodeInstruction(OpCodes.Callvirt,AccessTools.PropertySetter(typeof(Behaviour),"enabled"));var w=new CodeInstruction(OpCodes.Callvirt,typeof(StormyWeather).GetMethod("SwitchCamera"));foreach(var i in (IEnumerable<CodeInstruction>)Call("SafeCameraCleanup",(object)new[]{e1,e2,w})){}Assert(((MethodInfo)w.operand).Name=="SwitchWeatherCamera"&&((MethodInfo)e1.operand).Name=="SetCameraEnabled","Camera transpiler changed wrong calls");
  var assembly=AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName("IteratorFixture"),AssemblyBuilderAccess.Run);var tb=assembly.DefineDynamicModule("Fixture").DefineType("Iterator",TypeAttributes.Public);tb.DefineField("<>4__this",typeof(ExtractionFixture),FieldAttributes.Public);var mb=tb.DefineMethod("MoveNext",MethodAttributes.Public,typeof(bool),Type.EmptyTypes);mb.GetILGenerator().Emit(OpCodes.Ldc_I4_0);mb.GetILGenerator().Emit(OpCodes.Ret);var iterator=tb.CreateType();
  var category=new CodeInstruction(OpCodes.Ldstr,"lost");var rpc=new CodeInstruction(OpCodes.Call,typeof(ExtractionFixture).GetMethod("PlayAudioClientRpc"));var corrected=new List<CodeInstruction>((IEnumerable<CodeInstruction>)Call("CorrectExtractionSoundType",new[]{category,rpc},iterator.GetMethod("MoveNext")));Assert(corrected.Count==4&&((MethodInfo)corrected[2].operand).Name=="ExtractionSoundType"&&ReferenceEquals(corrected[3],rpc),"LGU sound-type fix altered RPC delivery or did not replace the hardcoded category");
  var waiting=new UnlockableSuit {__rpc_exec_stage=Stage.Execute};GameNetworkManager.Instance.localPlayerController=null;Call("SuitReadyOrDefer",waiting,0);Assert(waiting.LastCoroutine.MoveNext(),"Missing player was not awaited");Time.realtimeSinceStartup=12;Assert(!waiting.LastCoroutine.MoveNext()&&UnlockableSuit.Applied==1,"Expired suit message was replayed");
  var diagnostics=new BepInEx.Logging.ManualLogSource();FixLog.Initialize(diagnostics);MysteryServerRpc();MysteryServerRpc();Assert(diagnostics.Warnings.Count==1&&diagnostics.Warnings[0].Contains("MysteryServerRpc"),"Ownership diagnostic did not identify and deduplicate the caller");
  Console.WriteLine("PASS: client/server fuel authority, matching host/client enemy tables, vent RPC stages, stale meteors, scanner startup, extraction audio pools, local pickup sync restoration, deferred suits and camera teardown.");
  Console.WriteLine("PASS: targeted gameplay transpilers, fail-fast unknown-code guard, property-backed emote camera and bounded suit wait.");
  VoiceHarness.Run();
  var trap=new TrapFixture {IsServer=true};
  var trapType=typeof(EnemyTrapFix);
  typeof(PlayerTrapFix).GetField("log",StaticPrivate).SetValue(null,diagnostics);
  var names=new[]{ "cooldown", "pending", "teleport", "prime" };
  object[] members={typeof(TrapFixture).GetField("Cooldown"),typeof(TrapFixture).GetField("Pending"),typeof(TrapFixture).GetMethod("Teleport"),typeof(TrapFixture).GetMethod("Prime")};
  for(int i=0;i<names.Length;i++)trapType.GetField(names[i],BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,members[i]);
  var trigger=trapType.GetMethod("TryTeleportEnemy",BindingFlags.Static|BindingFlags.NonPublic);
  var target=new EnemyAI{agent=new UnityEngine.AI.NavMeshAgent()};
  var collider=new Collider{Parent=new EnemyAICollisionDetect{mainScript=target}};
  RoundManager.Instance.insideAINodes=new[]{new GameObject("inside node")};
  UnityEngine.AI.NavMesh.Found=false;trigger.Invoke(null,new object[]{trap,collider});Assert(trap.Primed==0,"Trap primed without a valid NavMesh point");
  UnityEngine.AI.NavMesh.Found=true;trigger.Invoke(null,new object[]{trap,collider});trigger.Invoke(null,new object[]{trap,collider});Assert(trap.Primed==1&&trap.Pending.Contains(target)&&trap.LastCoroutine!=null,"Child collider pickup or deduplication failed");
  Console.WriteLine("PASS: interior trap resolves a nested enemy hitbox and waits for a valid NavMesh destination.");
  Ready();
  var destination=typeof(PlayerTrapFix).GetMethod("ValidatePlayerDestination",StaticPrivate);
  object[] request={trap,0,new Vector3{x=10}};
  Assert((bool)destination.Invoke(null,request)&&((Vector3)request[2]).x==10,"Sending stage must keep the original request");
  trap.__rpc_exec_stage=Stage.Execute;
  RoundManager.Instance.insideAINodes=new[]{new GameObject("clear interior")};
  Assert((bool)destination.Invoke(null,request)&&((Vector3)request[2]).x==0,"Server did not replace blocked landing");
  Physics.Blocked=true;
  Assert(!(bool)destination.Invoke(null,request),"Trap accepted blocked candidate and fallback");
  Physics.Blocked=false; Physics.Floor=false;
  Assert(!(bool)destination.Invoke(null,request),"Trap accepted a spot without a floor");
  Physics.Floor=true; trap.IsServer=false;
  Assert(!(bool)destination.Invoke(null,request),"Client processed the server-side destination validation");
  Set("deathVoicePlayer",typeof(DeathVoiceFixture).GetField("playerControllerB"));
  var voice=new DeathVoiceFixture{playerControllerB=StartOfRound.Instance.allPlayerScripts[0]};
  voice.playerControllerB.deadBody=new Component();
  object[] body={voice,null};
  Assert((bool)M("DeathVoiceBody").Invoke(null,body),"Existing body did not retain MoreScreams behaviour");
  Object.Destroy(voice.playerControllerB.deadBody);
  Assert(!(bool)M("DeathVoiceBody").Invoke(null,body)&&body[1]==null,"Destroyed body reached original MoreScreams getter");
  object[] source={voice,new Transform()};
  Assert(!(bool)M("DeathVoiceSource").Invoke(null,source)&&source[1]==null,"Missing voice source reached original getter");
  Object.Destroy(voice.playerControllerB);
  object[] expired={voice,false};
  Assert(!(bool)M("DeathVoicePlayerPresent").Invoke(null,expired)&&(bool)expired[1],"Disconnected voice state was not expired");
  Console.WriteLine("PASS: host trap validation covers clear alternative, blocked volume and missing floor; MoreScreams handles removed body, source and player.");
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static void MysteryServerRpc(){Call("OnUnityLog","Only the owner can invoke a ServerRpc that requires ownership!","",LogType.Error);}
}
namespace LethalCasino.Custom { public class Jukebox:UnityEngine.MonoBehaviour { public bool powerOn; public UnityEngine.AudioSource audioSource; } }
class DeathVoiceFixture {public PlayerControllerB playerControllerB;}
class TrapFixture:NetworkBehaviour {
 public NetworkVariable<float> Cooldown=new NetworkVariable<float>(0);
 public List<EnemyAI> Pending=new List<EnemyAI>();
 public int Primed;
 public IEnumerator Teleport(EnemyAI enemy,Vector3 position){yield break;}
 public void Prime(){Primed++;}
}
