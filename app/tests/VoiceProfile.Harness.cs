using System;
using System.Reflection;
using BepInEx.Configuration;
using CEGACompany;
using UnityEngine;
class VoiceFixture {public EnemyAI ai;public AudioSource audioSource;}
static class VoiceHarness {
 static Type t=typeof(VoiceProfile);
 static object Call(string n,params object[] a){return t.GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,a);}
 static void Set(string n,object x){t.GetField(n,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,x);}
 static void Assert(bool x,string why){if(!x)throw new Exception(why);}
 public static void Run(){
  VoiceProfile.Configure(new ConfigFile(),new BepInEx.Logging.ManualLogSource());
  Assert(VoiceProfile.Delay(true)==20&&VoiceProfile.Delay(false)==30,"Voice intervals were not increased");
  var mask=new GameObject("mask");var renderer=mask.AddComponent<MeshRenderer>();var body=new Renderer();var enemy=new MaskedPlayerEnemy {maskTypes=new[]{mask},maskEyesGlow=new[]{new MeshRenderer()},maskEyesGlowLight=new Light()};
  Call("HideMaskVisuals",enemy);Assert(!renderer.enabled&&!enemy.maskEyesGlow[0].enabled&&!enemy.maskEyesGlowLight.enabled&&body.enabled,"Mask hiding changed body or failed to hide eyes");renderer.enabled=true;Call("HideMaskVisuals",enemy);Assert(!renderer.enabled,"AI visibility updates could reveal mask again");
  Set("voiceField",typeof(VoiceFixture).GetField("audioSource"));Set("enemyField",typeof(VoiceFixture).GetField("ai"));
  var creature=new GameObject("voiceless creature").AddComponent<EnemyAI>();var behaviour=new VoiceFixture {ai=creature};Time.time=100;
  StartOfRound.Instance=new StartOfRound {localPlayerController=new GameObject("listener").AddComponent<GameNetcodeStuff.PlayerControllerB>()};
  creature.transform.position=new Vector3 {x=100};Assert(!(bool)Call("BeforeAttempt",behaviour),"Distant creature consumed the shared voice opportunity");creature.transform.position=new Vector3();
  Assert((bool)Call("BeforeAttempt",behaviour)&&behaviour.audioSource!=null&&behaviour.audioSource.spatialBlend==1&&behaviour.audioSource.maxDistance==30,"Voiceless creature did not get a positional emitter");var emitter=behaviour.audioSource;
  Call("SampleTaken",true);Call("AfterAttempt");Time.time=105;Assert(!(bool)Call("BeforeAttempt",behaviour),"Shared voice gap not respected");Time.time=111;Assert((bool)Call("BeforeAttempt",behaviour)&&ReferenceEquals(emitter,behaviour.audioSource),"Voice source leaked/recreated or cooldown never expired");
  Console.WriteLine("PASS: longer voice intervals, mask-only hiding, re-hide after AI updates, dedicated creature voice emitter and shared cooldown.");
 }
}
