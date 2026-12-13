using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace CEGACompany
{
    [BepInPlugin("cega.company.backgroundmusic", "CEGA Minecraft Background", "1.0.0")]
    public sealed class BackgroundMusic : BaseUnityPlugin
    {
        private ConfigEntry<bool> enabledMusic;
        private ConfigEntry<float> volume;
        private ConfigEntry<bool> duckNearBoombox;
        private ConfigEntry<Key> toggleKey;
        private ConfigEntry<Key> nextKey;
        private AudioSource source;
        private GameObject player;
        private AudioClip ownedClip;
        private string[] tracks;
        private readonly System.Random random = new System.Random();
        private int lastTrack = -1;
        private bool skip;
        private bool duck;
        private float nextEnvironmentCheck;
        private Type menuType;
        private FieldInfo menuSourceField;
        private FieldInfo menuClipField;
        private Type boomboxType;
        private FieldInfo boomboxSourceField;
        private readonly Dictionary<AudioSource, AudioClip> mutedMenu = new Dictionary<AudioSource, AudioClip>();

        private void Awake()
        {
            enabledMusic = Config.Bind("Music", "Enabled", true, "Personal Minecraft background music in menus, on the ship and during expeditions.");
            volume = Config.Bind("Music", "Volume", 0.12f, new ConfigDescription("Background volume (0-1).", new AcceptableValueRange<float>(0f, 1f)));
            duckNearBoombox = Config.Bind("Music", "DuckNearBoombox", true, "Lower background music near a playing boombox.");
            toggleKey = Config.Bind("Controls", "ToggleKey", Key.F6, "Turn background music on/off.");
            nextKey = Config.Bind("Controls", "NextTrackKey", Key.F7, "Skip to another background track.");
            string folder = Path.Combine(Path.GetDirectoryName(typeof(BackgroundMusic).Assembly.Location), "Tracks");
            tracks = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.mp3", SearchOption.TopDirectoryOnly) : new string[0];
            Array.Sort(tracks, StringComparer.OrdinalIgnoreCase);
            if (tracks.Length == 0)
            {
                Logger.LogError("No Minecraft background tracks found at " + folder + ". Rebuild the complete V10 pack.");
                return;
            }
            player = new GameObject("CEGA Minecraft Background Player");
            DontDestroyOnLoad(player);
            source = player.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = volume.Value;
            source.ignoreListenerPause = false;
            menuType = AccessTools.TypeByName("MenuManager");
            if (menuType != null)
            {
                menuSourceField = AccessTools.Field(menuType, "MenuAudio");
                menuClipField = AccessTools.Field(menuType, "menuMusic");
            }
            boomboxType = AccessTools.TypeByName("BoomboxItem");
            if (boomboxType != null) boomboxSourceField = AccessTools.Field(boomboxType, "boomboxAudio");
            Logger.LogInfo("Minecraft background ready: " + tracks.Length + " tracks. F6 toggle, F7 next. Independent from boombox playback.");
            StartCoroutine(Playlist());
        }

        private void Update()
        {
            if (source == null) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (toggleKey.Value != Key.None && keyboard[toggleKey.Value].wasPressedThisFrame) enabledMusic.Value = !enabledMusic.Value;
                if (nextKey.Value != Key.None && keyboard[nextKey.Value].wasPressedThisFrame) skip = true;
            }
            if (Time.unscaledTime >= nextEnvironmentCheck)
            {
                nextEnvironmentCheck = Time.unscaledTime + 0.75f;
                if (enabledMusic.Value) SuppressMenuLoop();
                else RestoreMenuLoop();
                duck = duckNearBoombox.Value && NearbyBoomboxPlaying();
            }
            float targetVolume = enabledMusic.Value ? volume.Value * (duck ? 0.1f : 1f) : 0f;
            source.volume = Mathf.MoveTowards(source.volume, targetVolume, Time.unscaledDeltaTime * 0.3f);
        }

        private IEnumerator Playlist()
        {
            while (true)
            {
                while (!enabledMusic.Value) yield return null;
                int index = random.Next(tracks.Length);
                if (tracks.Length > 1 && index == lastTrack) index = (index + 1) % tracks.Length;
                lastTrack = index;
                skip = false;
                AudioClip clip = null;
                using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(tracks[index]).AbsoluteUri, AudioType.MPEG))
                {
                    DownloadHandlerAudioClip handler = (DownloadHandlerAudioClip)request.downloadHandler;
                    handler.streamAudio = true;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                        clip = DownloadHandlerAudioClip.GetContent(request);
                    else Logger.LogWarning("Background track failed: " + Path.GetFileName(tracks[index]) + " | " + request.error);
                }
                if (clip == null)
                {
                    yield return new WaitForSecondsRealtime(2f);
                    continue;
                }
                ownedClip = clip;
                if (!skip)
                {
                    source.clip = clip;
                    source.Play();
                    bool paused = false;
                    while (!skip)
                    {
                        if (!enabledMusic.Value && !paused) { source.Pause(); paused = true; }
                        else if (enabledMusic.Value && paused) { source.UnPause(); paused = false; }
                        if (AudioListener.pause) { yield return null; continue; }
                        if (!paused && !source.isPlaying) break;
                        yield return null;
                    }
                }
                source.Stop();
                source.clip = null;
                Destroy(clip);
                ownedClip = null;
                yield return null;
            }
        }

        private void SuppressMenuLoop()
        {
            if (menuType == null || menuSourceField == null || menuClipField == null) return;
            UnityEngine.Object menu = UnityEngine.Object.FindObjectOfType(menuType);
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
            AudioListener listener = UnityEngine.Object.FindObjectOfType<AudioListener>();
            if (listener == null) return false;
            foreach (UnityEngine.Object box in UnityEngine.Object.FindObjectsOfType(boomboxType))
            {
                AudioSource audio = boomboxSourceField.GetValue(box) as AudioSource;
                if (audio != null && audio.isPlaying && audio.volume > 0.001f &&
                    Vector3.Distance(audio.transform.position, listener.transform.position) < 35f) return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            StopAllCoroutines();
            RestoreMenuLoop();
            if (player != null) Destroy(player);
            if (ownedClip != null) Destroy(ownedClip);
        }
    }
}
