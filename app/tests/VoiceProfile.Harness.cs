using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using CEGACompany;
using UnityEngine;
class VoiceFixture {public EnemyAI ai;public AudioSource audioSource;}
static class VoiceHarness {
 static Type t=typeof(VoiceProfile);
 static object Call(string n,params object[] a){return t.GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,a);}
 static void Set(string n,object x){t.GetField(n,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,x);}
 static void Assert(bool x,string why){if(!x)throw new Exception(why);}
 static AudioClip Sample(float level) {
  var clip = new AudioClip { pcm = new float[3072] };
  for (int i = 1024; i < 2048; i++) clip.pcm[i] = level * (i % 2 == 0 ? 1 : -1);
  return clip;
 }
 static void CheckLevels(AudioSource emitter) {
  var quiet = Sample(0.08f);
  var loud = Sample(0.6f);
  Call("SampleTaken",true,false);
  Call("PlayCreatureSample",emitter,quiet);
  Assert(emitter.lastOneShotScale == 1f,"Custom effects were normalized as recordings");
  Call("SampleTaken",true,true);
  Call("PlayCreatureSample",emitter,quiet);
  float quietLevel = quiet.pcm[1024] * emitter.volume * emitter.lastOneShotScale;
  Call("PlayCreatureSample",emitter,loud);
  float loudLevel = loud.pcm[1024] * emitter.volume * emitter.lastOneShotScale;
  Assert(Math.Abs(quietLevel - 0.11f) < 0.001f && Math.Abs(loudLevel - quietLevel) < 0.001f,"Speech levels did not converge");
  quiet.pcm[2800] = 1f;
  Call("PlayCreatureSample",emitter,quiet);
  Assert(emitter.volume * emitter.lastOneShotScale <= 0.851f,"A transient exceeded the clip headroom");
  quiet.loadType = AudioClipLoadType.Streaming;
  Assert((float)Call("RecordingGain",quiet) == 1f && (float)Call("RecordingGain",Sample(0.001f)) == 1f,
   "Streamed clip or low-level noise did not retain reference gain");
  var play = new HarmonyLib.CodeInstruction(OpCodes.Callvirt,typeof(AudioSource).GetMethod("PlayOneShot",new[]{typeof(AudioClip)}));
  foreach (var instruction in (IEnumerable<HarmonyLib.CodeInstruction>)Call("MatchPlaybackLevel",(object)new[]{play})) {}
  Assert(((MethodInfo)play.operand).Name == "PlayCreatureSample","Voice level hook missed playback");
 }
 public static void Run(){
  VoiceProfile.Configure(new ConfigFile(),new BepInEx.Logging.ManualLogSource());
  Assert(VoiceProfile.Delay(true)==20&&VoiceProfile.Delay(false)==30,"Voice intervals were not increased");
  var mask=new GameObject("mask");var renderer=mask.AddComponent<MeshRenderer>();var body=new Renderer();var enemy=new MaskedPlayerEnemy {maskTypes=new[]{mask},maskEyesGlow=new[]{new MeshRenderer()},maskEyesGlowLight=new Light()};
  Call("HideMaskVisuals",enemy);Assert(!renderer.enabled&&!enemy.maskEyesGlow[0].enabled&&!enemy.maskEyesGlowLight.enabled&&body.enabled,"Mask hiding changed body or failed to hide eyes");renderer.enabled=true;Call("HideMaskVisuals",enemy);Assert(!renderer.enabled,"AI visibility updates could reveal mask again");
  Set("voiceField",typeof(VoiceFixture).GetField("audioSource"));Set("enemyField",typeof(VoiceFixture).GetField("ai"));
  var creature=new GameObject("voiceless creature").AddComponent<EnemyAI>();var behaviour=new VoiceFixture {ai=creature};Time.time=100;
  StartOfRound.Instance=new StartOfRound {localPlayerController=new GameObject("listener").AddComponent<GameNetcodeStuff.PlayerControllerB>()};
  creature.transform.position=new Vector3 {x=30};Assert(!(bool)Call("BeforeAttempt",behaviour),"Creature at silent range consumed the shared voice opportunity");creature.transform.position=new Vector3();
  Assert((bool)Call("BeforeAttempt",behaviour)&&behaviour.audioSource!=null&&behaviour.audioSource.spatialBlend==1&&behaviour.audioSource.maxDistance==30,"Voiceless creature did not get a positional emitter");var emitter=behaviour.audioSource;
  Assert(emitter.minDistance==2f && emitter.rolloffMode==AudioRolloffMode.Linear && emitter.dopplerLevel==0f,"Creature voice falloff or motion profile changed");
  CheckLevels(emitter);
  Call("AfterAttempt");Time.time=105;Assert(!(bool)Call("BeforeAttempt",behaviour),"Shared voice gap not respected");Time.time=111;Assert((bool)Call("BeforeAttempt",behaviour)&&ReferenceEquals(emitter,behaviour.audioSource),"Voice source leaked/recreated or cooldown never expired");
  Console.WriteLine("PASS: recorded voice normalization, peak headroom, custom-sound bypass, 3D rolloff, emitter reuse and shared cooldown.");
 }
}
