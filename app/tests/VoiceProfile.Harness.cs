using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Reflection.Emit;
using BepInEx.Configuration;
using CEGACompany;
using UnityEngine;
namespace NAudio.Wave { public class WaveFormat { public int SampleRate, Channels; } }
class VoiceFixture {public EnemyAI ai;public AudioSource audioSource;}
static class VoiceHarness {
 static Type t=typeof(VoiceProfile);
 static object Call(string n,params object[] a){return t.GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,a);}
 static void Set(string n,object x){t.GetField(n,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,x);}
 static void Assert(bool x,string why){if(!x)throw new Exception(why);}
 static AudioClip Sample(float level) {
  var clip = new AudioClip { pcm = new float[3072], frequency = 8000 };
  for (int i = 1024; i < 2048; i++) clip.pcm[i] = level * (i % 2 == 0 ? 1 : -1);
  return clip;
 }
 static void CheckLevels(EnemyAI creature, AudioSource emitter) {
  var quiet = Sample(0.08f);
  var loud = Sample(0.6f);
  // MatchPlayer should not change level after the playback plan has limited the peak.
  emitter.lastOneShotScale = 0f;
  Call("SampleTaken",true,false);
  Call("PlayCreatureSample",emitter,quiet);
  Assert(Math.Abs(emitter.lastOneShotScale - 1f) < 0.001f,"Custom effects were normalized as recordings");
  Call("SampleTaken",true,true);
  Call("PlayCreatureSample",emitter,quiet);
  Assert(Math.Abs(emitter.lastOneShotScale - 1f) < 0.001f,"MatchPlayer changed the original level");
  emitter.lastOneShotScale = 0f;
  Assert(VoiceProfile.PlayShared(creature,quiet.pcm,quiet.frequency) == null &&
   Math.Abs(emitter.lastOneShotScale - 1f) < 0.001f,"Receiver changed the MatchPlayer gain");
  var legacy = new ConfigFile();
  legacy.Settings["Voices.PlaybackMode"] = "LegacyNormalize";
  legacy.Settings["Voices.NormalizeRecordings"] = true;
  VoiceProfile.Configure(legacy,new BepInEx.Logging.ManualLogSource());
  Call("SampleTaken",true,false);
  Call("PlayCreatureSample",emitter,quiet);
  Assert(Math.Abs(emitter.lastOneShotScale - 1f) < 0.001f,"Legacy mode normalized a custom effect");
  Call("SampleTaken",true,true);
  Call("PlayCreatureSample",emitter,quiet);
  float quietLevel = quiet.pcm[1024] * emitter.volume * emitter.lastOneShotScale;
  Call("PlayCreatureSample",emitter,loud);
  float loudLevel = loud.pcm[1024] * emitter.volume * emitter.lastOneShotScale;
  Assert(Math.Abs(quietLevel - 0.11f) < 0.001f && Math.Abs(loudLevel - quietLevel) < 0.001f,"Speech levels did not converge");
  quiet.pcm[2800] = 1f;
  Call("PlayCreatureSample",emitter,quiet);
  Assert(emitter.volume * emitter.lastOneShotScale <= 0.851f,"A transient exceeded the clip headroom");
  float hostGain = emitter.lastOneShotScale;
  emitter.lastOneShotScale = 0f;
  Assert(VoiceProfile.PlayShared(creature,quiet.pcm,quiet.frequency) == null &&
   Math.Abs(emitter.lastOneShotScale - hostGain) < 0.001f,"Receiver and host normalized differently");
  quiet.loadType = AudioClipLoadType.Streaming;
  Assert((float)Call("RecordingGain",quiet) == 1f && (float)Call("RecordingGain",Sample(0.001f)) == 1f,
   "Streamed clip or low-level noise did not retain reference gain");
  var play = new HarmonyLib.CodeInstruction(OpCodes.Callvirt,typeof(AudioSource).GetMethod("PlayOneShot",new[]{typeof(AudioClip)}));
  foreach (var instruction in (IEnumerable<HarmonyLib.CodeInstruction>)Call("MatchPlaybackLevel",(object)new[]{play})) {}
  Assert(((MethodInfo)play.operand).Name == "PlayCreatureSample","Voice level hook missed playback");
 }
 public static void Run(){
  VoiceProfile.Configure(new ConfigFile(),new BepInEx.Logging.ManualLogSource());
  Assert(Math.Abs(VoiceProfile.Delay(new MaskedPlayerEnemy())-12f)<0.001f&&Math.Abs(VoiceProfile.Delay(new EnemyAI())-18f)<0.001f,"Incorrect default mimic or neutral voice interval");
  var mask=new GameObject("mask");var renderer=mask.AddComponent<MeshRenderer>();var body=new Renderer();var enemy=new MaskedPlayerEnemy {maskTypes=new[]{mask},maskEyesGlow=new[]{new MeshRenderer()},maskEyesGlowLight=new Light()};
  Call("HideMaskVisuals",enemy);Assert(!renderer.enabled&&!enemy.maskEyesGlow[0].enabled&&!enemy.maskEyesGlowLight.enabled&&body.enabled,"Mask hiding changed body or failed to hide eyes");renderer.enabled=true;Call("HideMaskVisuals",enemy);Assert(!renderer.enabled,"AI visibility updates could reveal mask again");
  Set("voiceField",typeof(VoiceFixture).GetField("audioSource"));Set("enemyField",typeof(VoiceFixture).GetField("ai"));
  var creature=new GameObject("voiceless creature").AddComponent<EnemyAI>();var behaviour=new VoiceFixture {ai=creature};Time.time=100;
  StartOfRound.Instance=new StartOfRound {localPlayerController=new GameObject("listener").AddComponent<GameNetcodeStuff.PlayerControllerB>()};
  creature.transform.position=new Vector3 {x=30};Assert(!(bool)Call("BeforeAttempt",behaviour),"Creature at silent range started playback");creature.transform.position=new Vector3();
  Time.time=101;Assert(!(bool)Call("BeforeAttempt",behaviour),"Out-of-range retry fired early");
  Time.time=102;
  Assert((bool)Call("BeforeAttempt",behaviour)&&behaviour.audioSource!=null&&behaviour.audioSource.spatialBlend==1&&behaviour.audioSource.maxDistance==30,"Voiceless creature did not get a positional emitter");var emitter=behaviour.audioSource;
  Assert(emitter.minDistance==2f && emitter.rolloffMode==AudioRolloffMode.Linear && emitter.dopplerLevel==0f,"Creature voice falloff or motion profile changed");
  CheckLevels(creature,emitter);
  VoiceProfile.Configure(new ConfigFile(),new BepInEx.Logging.ManualLogSource());
  Call("AfterAttempt");
  var other = new VoiceFixture { ai = new GameObject("second creature").AddComponent<EnemyAI>() };
  Assert((bool)Call("BeforeAttempt",other),"One creature blocked another creature");
  Call("AfterAttempt");Time.time=121;
  Assert((bool)Call("BeforeAttempt",behaviour)&&ReferenceEquals(emitter,behaviour.audioSource),"Voice source leaked/recreated or cooldown never expired");
  CheckLibrary(emitter);
  Console.WriteLine("PASS: recorded voice normalization, peak headroom, custom-sound bypass, 3D rolloff, emitter reuse and independent creature timing.");
 }
 static float[] Tone(int hz, double seconds, double rate) {
  int count = (int)(hz * seconds);
  float[] pcm = new float[count];
  for (int i = 0; i < count; i++) pcm[i] = (float)Math.Sin(i * rate);
  return pcm;
 }
 static void CheckLibrary(AudioSource emitter) {
  string own = "peer-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
  string dir = Path.Combine(Path.GetTempPath(), "cega-voices-" + Guid.NewGuid().ToString("N"));
  VoiceLibrary.UseFolder(dir, own);
  Assert(VoiceLibrary.Weight(0) == 4d && Math.Abs(VoiceLibrary.Weight(1) - 0.5d) < 1e-9 && Math.Abs(VoiceLibrary.Weight(5) - (1d / 6d)) < 1e-9, "Phrase weights changed");
  Assert(VoiceLibrary.Capture(Tone(8000, 1.0, 0.2), 8000, own, 1) == 0, "A clip under 1.5s entered the library");
  float[] edged = new float[8000 * 3];
  for (int i = 4000; i < 20000; i++) edged[i] = (i % 2 == 0) ? 0.5f : -0.5f;
  Assert(VoiceLibrary.Capture(edged, 8000, own, 10) == 1, "Trimmed speech was dropped");
  VoiceLibrary.Phrase trimmed = VoiceLibrary.ChoosePhrase();
  Assert(trimmed != null && trimmed.Pcm != null && trimmed.Pcm.Length >= 15000 && trimmed.Pcm.Length <= 17000, "Silence was not trimmed to about two seconds");
  string splitDir = dir + "-split";
  VoiceLibrary.UseFolder(splitDir, own);
  Assert(VoiceLibrary.Capture(Tone(8000, 8, 0.11), 8000, own, 20) == 2, "An 8s line was not cut into 6s and 2s");
  Assert(VoiceLibrary.Capture(Tone(8000, 7, 0.17), 8000, own, 40) == 1, "A short tail was kept");
  string dupDir = dir + "-dup";
  VoiceLibrary.UseFolder(dupDir, own);
  float[] once = Tone(8000, 2, 0.23);
  Assert(VoiceLibrary.Capture(once, 8000, own, 50) == 1 && VoiceLibrary.Capture(once, 8000, own, 60) == 0 && VoiceLibrary.Count == 1, "A near-duplicate took a second slot");
  string fifoDir = dir + "-fifo";
  VoiceLibrary.Open(true, true, false, 30, fifoDir, own);
  long created = DateTime.UtcNow.Ticks;
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.03), 8000, own, created) == 1, "Oldest phrase was not stored");
  for (int i = 0; i < 23; i++) Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.04 + i * 0.004), 8000, own, created + 1 + i) == 1, "Distinct phrase " + i + " was rejected");
  Assert(VoiceLibrary.Count == 24, "A speaker filled more than 24 slots before the cap");
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.2), 8000, own, created + 30) == 1, "The phrase past the speaker cap was rejected");
  bool oldestKept = false;
  for (int i = 0; i < VoiceLibrary.Phrases.Count; i++) if (VoiceLibrary.Phrases[i].CreatedUtc == created) oldestKept = true;
  Assert(VoiceLibrary.Count == 24 && !oldestKept, "The oldest phrase of a full speaker was not evicted");
  string cara = "peer-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
  string dan = "peer-cccccccccccccccccccccccccccccccc";
  for (int i = 0; i < 24; i++) Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.31 + i * 0.004), 8000, cara, created + 100 + i) == 1, "Second speaker phrase " + i + " was rejected");
  for (int i = 0; i < 12; i++) Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.51 + i * 0.004), 8000, dan, created + 200 + i) == 1, "Third speaker phrase " + i + " was rejected");
  Assert(VoiceLibrary.Count == 60, "Three speakers did not fill the shelf of 60");
  long shelfOldest = long.MaxValue;
  for (int i = 0; i < VoiceLibrary.Phrases.Count; i++) if (VoiceLibrary.Phrases[i].CreatedUtc < shelfOldest) shelfOldest = VoiceLibrary.Phrases[i].CreatedUtc;
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.77), 8000, dan, created + 400) == 1, "A phrase on a full shelf was rejected");
  bool shelfOldestKept = false;
  for (int i = 0; i < VoiceLibrary.Phrases.Count; i++) if (VoiceLibrary.Phrases[i].CreatedUtc == shelfOldest) shelfOldestKept = true;
  Assert(VoiceLibrary.Count == 60 && !shelfOldestKept, "The oldest phrase on a full shelf was not evicted");
  VoiceLibrary.Close();
  VoiceLibrary.Open(true, true, false, 30, fifoDir, own);
  Assert(VoiceLibrary.Count == 60 && Directory.GetFiles(Path.Combine(fifoDir, "clips"), "*.wav").Length == 60,
   "Closing and reopening lost saved phrases from a full archive");
  string pickDir = dir + "-pick";
  string bobPeer = VoiceLibrary.PeerForRecording("Decoded_Bob_4_99.wav", own, "Alice");
  string otherPeer = VoiceLibrary.PeerForRecording("C:/x/Decoded_Cool_Name_8_99.wav", own, "Alice");
  Assert(VoiceLibrary.PeerForRecording("MicrophoneRawAudio_5.wav", own, "Alice") == own, "Local microphone was not tagged with the CEGA peer id");
  Assert(VoiceLibrary.PeerForRecording("Output_Alice_1_2.wav", own, "Alice") == own, "The local player's own playback was not tagged with the CEGA peer id");
  Assert(bobPeer.StartsWith("peer-") && bobPeer.IndexOf("Bob") < 0 && bobPeer != own && bobPeer != otherPeer, "Remote speaker id leaked a name or collided");
  VoiceLibrary.UseFolder(pickDir, own);
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.21), 8000, own, 10) == 1, "First local phrase missing");
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.31), 8000, own, 11) == 1, "Second local phrase missing");
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.41), 8000, bobPeer, 12) == 1, "Remote phrase missing");
  VoiceLibrary.SetActivePeer(own);
  VoiceLibrary.Unit = delegate { return 0; };
  VoiceLibrary.Phrase first = VoiceLibrary.ChoosePhrase();
  VoiceLibrary.ForgetLast();
  VoiceLibrary.Unit = delegate { return 0.5; };
  VoiceLibrary.Phrase preferred = VoiceLibrary.ChoosePhrase();
  Assert(first != null && preferred != null && preferred.Id != first.Id && preferred.PlayCount == 1 && preferred.PeerId == own, "A fresh phrase was not preferred over one already played");
  VoiceLibrary.Unit = delegate { return 0; };
  VoiceLibrary.Phrase repeated = VoiceLibrary.ChoosePhrase();
  Assert(repeated != null && repeated.Id != preferred.Id && repeated.PeerId == own, "The mimic repeated the line it just played or mixed speakers");
  for (int i = 0; i < 8; i++) Assert(VoiceLibrary.ChoosePhrase().PeerId == own, "Playback left the active speaker");
  VoiceLibrary.Unit = delegate { return 0.99; };
  VoiceLibrary.SetActivePeer("peer-missingpeer");
  VoiceLibrary.Phrase switched = VoiceLibrary.ChoosePhrase();
  Assert(switched != null && switched.PeerId == bobPeer && VoiceLibrary.ActivePeer == bobPeer, "An empty speaker was not replaced");
  string index = File.ReadAllText(Path.Combine(pickDir, "index.tsv"));
  Assert(index.IndexOf("Bob") < 0 && index.IndexOf("Alice") < 0 && index.IndexOf(bobPeer) >= 0, "The voice index stored a player name");
  int remembered = VoiceLibrary.Count;
  string active = VoiceLibrary.ActivePeer;
  VoiceLibrary.UseFolder(pickDir, own);
  Assert(VoiceLibrary.Count == remembered && VoiceLibrary.ActivePeer == active, "The library did not survive a reload");
  VoiceLibrary.Unit = null;
  string playDir = dir + "-play";
  VoiceLibrary.UseFolder(playDir, own);
  var custom = new AudioClip { name = "MicrophoneRawAudio_9", pcm = Tone(8000, 2, 0.27), frequency = 8000 };
  Call("SampleTaken", true, false);
  Call("PlayCreatureSample", emitter, custom);
  Assert(VoiceLibrary.Count == 0, "A custom sound entered the voice library");
  object request = new object();
  Call("RememberAudioUri", "file:///C:/Game/Dissonance_Diagnostics/Decoded_Bob_4_99.wav", request);
  var named = new AudioClip { name = "clip" };
  Call("NameLoadedClip", request, named);
  Assert(named.name.IndexOf("Decoded_Bob_4_99") >= 0, "A loaded recording lost the speaker file name");
  Call("RememberAudioUri", "file:///C:/other/music.wav", request);
  Call("NameLoadedClip", request, named);
  Assert(named.name.IndexOf("music.wav") < 0, "An unrelated download was renamed");
  Call("SampleTaken", true, true);
  Call("PlayCreatureSample", emitter, custom);
  Assert(VoiceLibrary.Count == 1 && VoiceLibrary.Phrases[0].PeerId == own, "A recording was not archived under the speaker peer id");
  string consent = dir + "-consent";
  VoiceLibrary.Open(true, false, false, 30, consent, own);
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.33), 8000, bobPeer, 70) == 1, "Another person's phrase was dropped from the session");
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.34), 8000, own, 71) == 1 && VoiceLibrary.Count == 2 && !File.Exists(Path.Combine(consent, "index.tsv")), "A session phrase was written to disk");
  string disk = dir + "-disk";
  CheckOutgoingArchive(dir + "-outgoing", own);
  VoiceLibrary.Open(true, true, false, 30, disk, own);
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.35), 8000, own, DateTime.UtcNow.AddDays(-40).Ticks) == 1, "An old phrase was not stored");
  VoiceLibrary.Open(true, true, false, 30, disk, own);
  Assert(VoiceLibrary.Count == 0, "A phrase older than 30 days was kept");
  VoiceLibrary.Open(true, true, false, 30, disk, own);
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.36), 8000, own, DateTime.UtcNow.Ticks) == 1, "A current phrase was not stored");
  AudioClip firstClip = VoiceLibrary.ChooseClip();
  AudioClip secondClip = VoiceLibrary.ChooseClip();
  Assert(!ReferenceEquals(firstClip, null) && firstClip.destroyed && !ReferenceEquals(secondClip, null) && !secondClip.destroyed, "The previous library clip was not released");
  AudioClip kept = VoiceLibrary.ChooseClip(1);
  AudioClip beside = VoiceLibrary.ChooseClip(2);
  Assert(!ReferenceEquals(kept, null) && !kept.destroyed && !ReferenceEquals(beside, null) && !beside.destroyed, "Another mimic released a clip that was still in use");
  AudioClip live = VoiceLibrary.ChooseClip(9);
  VoiceLibrary.ReleaseOwner(9);
  Assert(!ReferenceEquals(live, null) && !live.destroyed, "The clip that is playing was destroyed with its mimic");
  VoiceLibrary.ReleaseClip();
  Assert(live.destroyed, "A retired clip survived the end of the lobby");
  Assert(VoiceLibrary.PeerForRecording("", own, "Alice") == null && VoiceLibrary.PeerForRecording("random-file", own, "Alice") == null, "An unknown clip was treated as this computer");
  string legacy = Path.Combine(Path.GetTempPath(), "cega-voice-legacy-" + Guid.NewGuid().ToString("N"));
  VoiceLibrary.UseFolder(legacy, own);
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.51), 8000, own, DateTime.UtcNow.Ticks) == 1, "Own legacy phrase was not stored");
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.52), 8000, bobPeer, DateTime.UtcNow.Ticks) == 1, "Foreign legacy phrase was not stored");
  File.WriteAllText(Path.Combine(legacy, "notes.txt"), "keep");
  VoiceLibrary.Open(true, true, false, 30, legacy, own);
  bool keptOwn = false, keptForeign = false;
  for (int i = 0; i < VoiceLibrary.Phrases.Count; i++)
  {
   if (VoiceLibrary.Phrases[i].PeerId == own) keptOwn = true;
   if (VoiceLibrary.Phrases[i].PeerId == bobPeer) keptForeign = true;
  }
  Assert(VoiceLibrary.Count == 2 && keptOwn && keptForeign && File.Exists(Path.Combine(legacy, "notes.txt")), "Opening the library dropped a crew phrase or a user file");
  VoiceLibrary.BeginSession();
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.61), 8000, bobPeer, DateTime.UtcNow.AddDays(-2).Ticks) == 1, "An older crew phrase was not stored");
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.62), 8000, bobPeer, DateTime.UtcNow.Ticks) == 1, "A fresh crew phrase was not stored");
  VoiceLibrary.Unit = delegate { return 0.99; };
  VoiceLibrary.Phrase fresh = VoiceLibrary.ChooseForDonor(bobPeer);
  Assert(fresh != null && fresh.CreatedUtc >= DateTime.UtcNow.AddMinutes(-1).Ticks, "A mimic did not prefer the fresh phrase");
  Assert(VoiceLibrary.ChooseForDonor("peer-missingpeer") == null, "A copied player without phrases borrowed another voice");
  VoiceLibrary.Phrase anyone = VoiceLibrary.ChooseForDonor(null);
  Assert(anyone != null, "A faceless mimic found an empty shelf");
  byte[][] chunks = VoiceLibrary.PackPhrase(fresh, 3, 0x8000000000000001UL);
  VoiceLibrary.WireClip roundTrip = VoiceLibrary.Unpack(chunks);
  Assert(roundTrip != null && roundTrip.ObjectId == 0x8000000000000001UL && roundTrip.PeerId == bobPeer && roundTrip.Pcm.Length == fresh.Pcm.Length, "The shared phrase did not survive the lobby packet");
  float drift = Math.Abs(roundTrip.Pcm[roundTrip.Pcm.Length / 2] - fresh.Pcm[fresh.Pcm.Length / 2]);
  Assert(drift < 0.001f, "The shared phrase changed the recorded voice");
  VoiceLibrary.Unit = null;
  Assert(VoiceLibrary.RegisterClient(7, bobPeer) && !VoiceLibrary.RegisterClient(7, own) && VoiceLibrary.PeerForClient(7) == bobPeer, "A second hello rebound the sender");
  Assert(!VoiceLibrary.RegisterClient(8, bobPeer) && VoiceLibrary.PeerForClient(7) == bobPeer, "One peer was bound to two senders");
  int archived = VoiceLibrary.Count;
  int generation = VoiceLibrary.LobbyGeneration;
  VoiceLibrary.BeginLobby();
  Assert(VoiceLibrary.LobbyGeneration == generation + 1 && VoiceLibrary.Count == archived && VoiceLibrary.PeerForClient(7) == bobPeer, "A new lobby deleted the phrase archive");
  VoiceLibrary.EndConnection();
  Assert(VoiceLibrary.PeerForClient(7) == null && VoiceLibrary.Count == archived, "Disconnect deleted the phrase archive");
  Assert(VoiceLibrary.VoiceAdmission.DirectionAllows(2, true, false, false) && !VoiceLibrary.VoiceAdmission.DirectionAllows(2, true, false, true), "A phrase was accepted from the wrong side");
  Assert(VoiceLibrary.VoiceAdmission.DirectionAllows(3, false, true, false) && !VoiceLibrary.VoiceAdmission.DirectionAllows(3, true, true, false), "Playback was accepted on the host");
  Assert(VoiceLibrary.VoiceAdmission.BagKey(2, 9, 3, "abc") != VoiceLibrary.VoiceAdmission.BagKey(1, 9, 3, "abc"), "Two lobbies shared one transfer key");
  Assert(VoiceLibrary.VoiceAdmission.DecideBag(true, 2, 2, true, true, 1, 1, 0, 20) == VoiceLibrary.VoiceAdmission.BagDecision.IgnoreDuplicate, "A repeated chunk was counted twice");
  Assert(VoiceLibrary.VoiceAdmission.DecideBag(true, 2, 2, true, false, 1, 1, 0, 20) == VoiceLibrary.VoiceAdmission.BagDecision.DropConflict, "A conflicting chunk replaced the transfer");
  Assert(VoiceLibrary.VoiceAdmission.DecideBag(false, 0, 2, false, false, 64, 1, 0, 20) == VoiceLibrary.VoiceAdmission.BagDecision.Reject, "The global transfer cap was ignored");
  Assert(VoiceLibrary.VoiceAdmission.DecideBag(true, 2, 2, false, false, 1, 1, VoiceLibrary.VoiceAdmission.MaxBufferedBytes - 10, 20) == VoiceLibrary.VoiceAdmission.BagDecision.Reject, "An existing transfer grew past the byte budget");
  Assert(VoiceLibrary.VoiceAdmission.DecideBag(true, 2, 2, true, true, 1, 1, VoiceLibrary.VoiceAdmission.MaxBufferedBytes, 20) == VoiceLibrary.VoiceAdmission.BagDecision.IgnoreDuplicate, "A duplicate was rejected as a new byte");
  int fullShelfBytes = 24 * ((6 * 16000 + 1499) / 1500) * 4096;
  Assert(24 <= VoiceLibrary.VoiceAdmission.MaxBagsPerSender && fullShelfBytes <= VoiceLibrary.VoiceAdmission.MaxBufferedBytes, "A full shelf of phrases no longer fits in the transfer caps");
  string deferred = Path.Combine(Path.GetTempPath(), "cega-voice-defer-" + Guid.NewGuid().ToString("N"));
  VoiceLibrary.DeferDisk = true;
  VoiceLibrary.LastDiskThread = 0;
  VoiceLibrary.Open(true, true, false, 30, deferred, own);
  int caller = Thread.CurrentThread.ManagedThreadId;
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.71), 8000, own, 90) == 1, "Deferred capture dropped the phrase");
  int spun = 0;
  while (VoiceLibrary.LastDiskThread == 0 && spun < 50) { Thread.Sleep(20); spun++; }
  Assert(VoiceLibrary.LastDiskThread != 0 && VoiceLibrary.LastDiskThread != caller, "Phrase disk write stayed on the caller");
  VoiceLibrary.FlushDisk();
  Assert(File.Exists(Path.Combine(deferred, "index.tsv")), "Deferred phrase was not written");
  VoiceLibrary.DeferDisk = false;
  VoiceLibrary.Close();
  try { Directory.Delete(deferred, true); } catch (Exception) {}
  VoiceLibrary.Open(false, false, true, 30, disk, own);
  Assert(VoiceLibrary.Capture(Tone(8000, 2, 0.37), 8000, own, 80) == 0 && !File.Exists(Path.Combine(disk, "index.tsv")) && !Directory.Exists(Path.Combine(disk, "clips")), "Disabling the library left files or kept recording");
  try { Directory.Delete(dir, true); Directory.Delete(splitDir, true); Directory.Delete(dupDir, true); Directory.Delete(fifoDir, true); Directory.Delete(pickDir, true); Directory.Delete(playDir, true); Directory.Delete(consent, true); Directory.Delete(disk, true); Directory.Delete(legacy, true); } catch (Exception) {}
 }
 static void CheckOutgoingArchive(string dir, string own) {
  try {
   VoiceLibrary.Open(true, true, false, 30, dir, own);
   LocalVoiceCapture.Discard();
   long timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
   LocalVoiceCapture.Drain(true, false, timestamp);
   LocalVoiceCapture.AddSamples(new ArraySegment<float>(Tone(8000, 2, 0.43)), 8000, timestamp);
   LocalVoiceCapture.Drain(false, true, timestamp);
   Assert(VoiceLibrary.Count == 1, "Outgoing speech required a creature to play a sample before archiving");
   VoiceLibrary.Close();
   VoiceLibrary.Open(true, true, false, 30, dir, own);
   var mimic = new MaskedPlayerEnemy();
   Set("attempting", mimic);
   object[] sample = new object[] { null, false, false };
   Call("CompleteSample", sample);
   Assert((bool)sample[2] && !(bool)sample[1] && sample[0] is AudioClip, "Mimic did not use a retained voice after a restart");
   VoiceLibrary.NoteMimic(mimic.GetInstanceID(), false);
   sample = new object[] { null, false, false };
   Call("CompleteSample", sample);
   Assert(!(bool)sample[2], "Mimic with a different voice donor used a local recording");
   object[] fallback = new object[] { new AudioClip(), false, true };
   Call("CompleteSample", fallback);
   Assert(!(bool)fallback[2] && ReferenceEquals(fallback[0], null), "A mimic without a donor phrase kept a fallback clip");
   Call("AfterAttempt");
   File.WriteAllText(Path.Combine(dir, "index.tsv"), "damaged");
   VoiceLibrary.Close();
   VoiceLibrary.Open(true, true, false, 30, dir, own);
   Assert(VoiceLibrary.Count == 1 && Directory.GetFiles(Path.Combine(dir, "clips"), "*.wav").Length == 1,
    "A damaged primary index discarded the recording preserved in the backup");
   Console.WriteLine("PASS: outgoing speech, restart, empty live pool fallback, and backup index recovery.");
  } finally { VoiceLibrary.Close(); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
 }
}
