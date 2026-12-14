using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using Dissonance;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace CEGACompany
{
    [BepInPlugin("cega.company.backgroundmusic", "CEGA Minecraft Background", "1.1.3")]
    public sealed class BackgroundMusic : BaseUnityPlugin
    {
        private ConfigEntry<bool> enabledMusic;
        private ConfigEntry<float> volume;
        private ConfigEntry<float> facilityVolume;
        private ConfigEntry<bool> duckNearBoombox;
        private ConfigEntry<bool> duckForVoiceChat;
        private ConfigEntry<Key> toggleKey;
        private ConfigEntry<Key> nextKey;
        private AudioSource source;
        private GameObject player;
        private AudioClip ownedClip;
        private string[] tracks;
        private string[] expeditionTracks;
        private bool expedition;
        private float silenceUntil;
        private readonly System.Random random = new System.Random();
        private int lastTrack = -1;
        private bool skip;
        private bool duck;
        private float voiceHoldUntil;
        private float nextVoiceCheck;
        private float voiceGain = 1f;
        private float nextEnvironmentCheck;
        private Type menuType;
        private FieldInfo menuSourceField;
        private FieldInfo menuClipField;
        private Type boomboxType;
        private FieldInfo boomboxSourceField;
        private Type jukeboxType;
        private FieldInfo jukeboxPowerField;
        private FieldInfo jukeboxAudioField;
        private UnityEngine.Object[] cachedJukeboxes = new UnityEngine.Object[0];
        private UnityEngine.Object cachedMenu;
        private bool menuSearched;
        private UnityEngine.Object[] cachedBoomboxes = new UnityEngine.Object[0];
        private AudioListener[] cachedListeners = new AudioListener[0];
        private float nextDiscovery;
        private readonly Dictionary<AudioSource, AudioClip> mutedMenu = new Dictionary<AudioSource, AudioClip>();

        private void Awake()
        {
            enabledMusic = Config.Bind("Music", "Enabled", true, "Personal Minecraft background music in menus, on the ship and during expeditions.");
            volume = Config.Bind("Music", "Volume", 0.12f, new ConfigDescription("Background volume in the menu, on the ship and outdoors (0-1).", new AcceptableValueRange<float>(0f, 1f)));
            facilityVolume = Config.Bind("Music", "FacilityVolume", 0f, new ConfigDescription("Background volume inside the facility. Cega keeps this at 0 so calm tracks stay out of the dungeon.", new AcceptableValueRange<float>(0f, 1f)));
            duckNearBoombox = Config.Bind("Music", "DuckNearBoombox", true, "Lower background music near a playing boombox.");
            duckForVoiceChat = Config.Bind("Music", "DuckForVoiceChat", true, "Fade the background down while players speak in game.");
            toggleKey = Config.Bind("Controls", "ToggleKey", Key.F6, "Turn background music on/off.");
            nextKey = Config.Bind("Controls", "NextTrackKey", Key.F7, "Skip to another background track.");
            string folder = Path.Combine(Path.GetDirectoryName(typeof(BackgroundMusic).Assembly.Location), "Tracks");
            tracks = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.mp3", SearchOption.TopDirectoryOnly) : new string[0];
            Array.Sort(tracks, StringComparer.OrdinalIgnoreCase);
            var darkTracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Ballad of the Cats", "Concrete Halls", "Dead Voxel", "Death",
                "Eleven", "Excuse", "The End", "Thirteen"
            };
            expeditionTracks = Array.FindAll(tracks, path => darkTracks.Contains(Path.GetFileNameWithoutExtension(path)));
            if (tracks.Length == 0)
            {
                Logger.LogError("No Minecraft background tracks found at " + folder + ". Rebuild Cega Company to download the background tracks.");
                return;
            }
            EnsurePlayer();
            menuType = AccessTools.TypeByName("MenuManager");
            if (menuType != null)
            {
                menuSourceField = AccessTools.Field(menuType, "MenuAudio");
                menuClipField = AccessTools.Field(menuType, "menuMusic");
            }
            boomboxType = AccessTools.TypeByName("BoomboxItem");
            if (boomboxType != null) boomboxSourceField = AccessTools.Field(boomboxType, "boomboxAudio");
            jukeboxType = AccessTools.TypeByName("LethalCasino.Custom.Jukebox");
            if (jukeboxType != null)
            {
                jukeboxPowerField = AccessTools.Field(jukeboxType, "powerOn");
                jukeboxAudioField = AccessTools.Field(jukeboxType, "audioSource");
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            Logger.LogInfo("Minecraft background ready: " + tracks.Length + " tracks. F6 toggle, F7 next. Independent from boombox playback.");
            StartCoroutine(Playlist());
        }

        private void Update()
        {
            if (tracks == null || tracks.Length == 0) return;
            StartOfRound round = StartOfRound.Instance;
            bool onExpedition = round != null && !round.inShipPhase && round.shipHasLanded;
            if (onExpedition != expedition)
            {
                expedition = onExpedition;
                silenceUntil = expedition ? Time.unscaledTime + random.Next(12, 26) : 0f;
                lastTrack = -1;
                if (source != null) source.Stop();
                skip = true;
            }
            EnsurePlayer();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (toggleKey.Value != Key.None && keyboard[toggleKey.Value].wasPressedThisFrame) enabledMusic.Value = !enabledMusic.Value;
                if (nextKey.Value != Key.None && keyboard[nextKey.Value].wasPressedThisFrame)
                {
                    skip = true;
                    silenceUntil = 0f;
                }
            }
            if (Time.unscaledTime >= nextEnvironmentCheck)
            {
                nextEnvironmentCheck = Time.unscaledTime + 0.75f;
                if (enabledMusic.Value) SuppressMenuLoop();
                else RestoreMenuLoop();
                duck = enabledMusic.Value && duckNearBoombox.Value && NearbyBoomboxPlaying();
                RefreshCasinoJukeboxes();
            }
            UpdateVoiceGain(round);
            float targetVolume = TargetVolume(round);
            source.volume = Mathf.MoveTowards(source.volume, targetVolume, Time.unscaledDeltaTime * 0.3f);
        }

        private float TargetVolume(StartOfRound round)
        {
            if (!enabledMusic.Value || CasinoMusicPlaying()) return 0f;
            float locationVolume = InsideFacility(round) ? facilityVolume.Value : volume.Value;
            return locationVolume * Math.Min(duck ? 0.1f : 1f, voiceGain);
        }

        private void UpdateVoiceGain(StartOfRound round)
        {
            float now = Time.unscaledTime;
            if (!duckForVoiceChat.Value || round == null)
                voiceHoldUntil = 0f;
            else if (now >= nextVoiceCheck)
            {
                nextVoiceCheck = now + 0.1f;
                if (HasVoiceChatActivity(round.voiceChatModule)) voiceHoldUntil = now + 0.4f;
            }
            bool voiceActive = now < voiceHoldUntil;
            voiceGain = Mathf.MoveTowards(voiceGain, voiceActive ? 0.3f : 1f,
                Time.unscaledDeltaTime * (voiceActive ? 5f : 0.9f));
        }

        private static bool InsideFacility(StartOfRound round)
        {
            var playerController = round == null ? null : round.localPlayerController;
            return round != null && !round.inShipPhase && playerController != null &&
                playerController.isInsideFactory && !playerController.isInHangarShipRoom;
        }

        private bool SilenceInside(StartOfRound round)
        {
            return InsideFacility(round) && facilityVolume.Value <= 0.0001f;
        }

        private static bool HasVoiceChatActivity(DissonanceComms comms)
        {
            if (comms == null || !comms.IsNetworkInitialized) return false;
            foreach (VoicePlayerState speaker in comms.Players)
            {
                if (!speaker.IsSpeaking) continue;
                if (speaker.IsLocalPlayer ? !comms.IsMuted :
                    !comms.IsDeafened && comms.RemoteVoiceVolume > 0f &&
                    !speaker.IsLocallyMuted && speaker.Volume > 0f) return true;
            }
            return false;
        }

        private IEnumerator Playlist()
        {
            while (true)
            {
                while (!enabledMusic.Value || SilenceInside(StartOfRound.Instance) || (expedition && (expeditionTracks.Length == 0 || Time.unscaledTime < silenceUntil))) yield return null;
                string[] pool = expedition ? expeditionTracks : tracks;
                bool startedOnExpedition = expedition;
                int index = random.Next(pool.Length);
                if (pool.Length > 1 && index == lastTrack) index = (index + 1) % pool.Length;
                lastTrack = index;
                skip = false;
                AudioClip clip = null;
                using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(pool[index]).AbsoluteUri, AudioType.MPEG))
                {
                    DownloadHandlerAudioClip handler = (DownloadHandlerAudioClip)request.downloadHandler;
                    handler.streamAudio = true;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                        clip = DownloadHandlerAudioClip.GetContent(request);
                    else Logger.LogWarning("Background track failed: " + Path.GetFileName(pool[index]) + " | " + request.error);
                }
                if (clip == null)
                {
                    yield return new WaitForSecondsRealtime(2f);
                    continue;
                }
                ownedClip = clip;
                EnsurePlayer();
                if (!skip)
                {
                    source.clip = clip;
                    source.Play();
                    bool paused = false;
                    while (!skip)
                    {
                        // Scene cleanup can destroy even a persistent audio object.
                        // Recreate it before touching native AudioSource properties.
                        bool recreated = EnsurePlayer();
                        if (clip == null) break;
                        if (recreated || source.clip != clip)
                        {
                            source.clip = clip;
                            paused = !enabledMusic.Value;
                            if (!paused) source.Play();
                        }
                        bool quiet = !enabledMusic.Value || SilenceInside(StartOfRound.Instance);
                        if (quiet && !paused) { source.Pause(); paused = true; }
                        else if (!quiet && paused) { source.UnPause(); paused = false; }
                        if (AudioListener.pause) { yield return null; continue; }
                        if (!paused && !source.isPlaying) break;
                        yield return null;
                    }
                }
                if (source != null) { source.Stop(); source.clip = null; }
                Destroy(clip);
                ownedClip = null;
                if (expedition && startedOnExpedition && !skip) silenceUntil = Time.unscaledTime + random.Next(45, 91);
                yield return null;
            }
        }

        private bool EnsurePlayer()
        {
            if (source != null) return false;
            if (player == null)
            {
                player = new GameObject("CEGA Minecraft Background Player");
                DontDestroyOnLoad(player);
            }
            source = player.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = TargetVolume(StartOfRound.Instance);
            source.ignoreListenerPause = false;
            return true;
        }

        private void SuppressMenuLoop()
        {
            if (menuType == null || menuSourceField == null || menuClipField == null) return;
            if (!menuSearched)
            {
                cachedMenu = UnityEngine.Object.FindObjectOfType(menuType);
                menuSearched = true;
            }
            UnityEngine.Object menu = cachedMenu;
            if (menu == null) return;
            AudioSource menuSource = menuSourceField.GetValue(menu) as AudioSource;
            AudioClip menuClip = menuClipField.GetValue(menu) as AudioClip;
            if (menuSource == null || menuClip == null || menuSource.clip != menuClip) return;
            // Clear only the looping menu clip. UI PlayOneShot sounds still work.
            mutedMenu[menuSource] = menuClip;
            menuSource.Stop();
            menuSource.clip = null;
        }

        private void RestoreMenuLoop()
        {
            foreach (KeyValuePair<AudioSource, AudioClip> entry in mutedMenu)
            {
                if (entry.Key == null || entry.Value == null || entry.Key.clip != null) continue;
                entry.Key.clip = entry.Value;
                entry.Key.Play();
            }
            mutedMenu.Clear();
        }

        private bool NearbyBoomboxPlaying()
        {
            if (boomboxType == null || boomboxSourceField == null) return false;
            // Discover objects infrequently; observe their live playback state every 0.75s.
            // Scene loads invalidate immediately. Newly spawned boxes join within five seconds.
            if (Time.unscaledTime >= nextDiscovery)
            {
                nextDiscovery = Time.unscaledTime + 5f;
                cachedBoomboxes = UnityEngine.Object.FindObjectsOfType(boomboxType);
                cachedListeners = UnityEngine.Object.FindObjectsOfType<AudioListener>();
            }
            AudioListener listener = null;
            foreach (AudioListener candidate in cachedListeners)
                if (candidate != null && candidate.isActiveAndEnabled) { listener = candidate; break; }
            if (listener == null) return false;
            foreach (UnityEngine.Object box in cachedBoomboxes)
            {
                if (box == null) continue;
                AudioSource audio = boomboxSourceField.GetValue(box) as AudioSource;
                if (audio != null && audio.isPlaying && audio.volume > 0.001f &&
                    (audio.transform.position - listener.transform.position).sqrMagnitude < 1225f) return true;
            }
            return false;
        }

        private void RefreshCasinoJukeboxes()
        {
            if (jukeboxType == null) return;
            cachedJukeboxes = UnityEngine.Object.FindObjectsOfType(jukeboxType);
        }

        private bool CasinoMusicPlaying()
        {
            if (jukeboxPowerField == null || jukeboxAudioField == null) return false;
            foreach (UnityEngine.Object box in cachedJukeboxes)
            {
                if (box == null) continue;
                object power = jukeboxPowerField.GetValue(box);
                if (!(power is bool) || !(bool)power) continue;
                AudioSource audio = jukeboxAudioField.GetValue(box) as AudioSource;
                if (audio != null && audio.isPlaying && audio.volume > 0.001f) return true;
            }
            return false;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            menuSearched = false;
            cachedMenu = null;
            cachedBoomboxes = new UnityEngine.Object[0];
            cachedJukeboxes = new UnityEngine.Object[0];
            cachedListeners = new AudioListener[0];
            nextDiscovery = 0f;
            nextEnvironmentCheck = 0f;
            nextVoiceCheck = 0f;
            voiceHoldUntil = 0f;
            voiceGain = 1f;
            duck = false;
            var removed = new List<AudioSource>();
            foreach (var entry in mutedMenu) if (entry.Key == null) removed.Add(entry.Key);
            foreach (var key in removed) mutedMenu.Remove(key);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            StopAllCoroutines();
            RestoreMenuLoop();
            if (player != null) Destroy(player);
            if (ownedClip != null) Destroy(ownedClip);
        }
    }
}
