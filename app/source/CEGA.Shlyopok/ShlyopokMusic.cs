using System;
using System.IO;
using Unity.Netcode;
using UnityEngine;

namespace Cega.Shlyopok
{
    // The original instrumental is shared by all cats. Each source remains spatial and independent of NeedyCats' meows.
    public sealed class ShlyopokMusic : MonoBehaviour
    {
        private static AudioClip clip;
        private AudioSource source;

        private static AudioClip GetClip()
        {
            if (clip != null) return clip;
            using (BinaryReader reader = new BinaryReader(ShlyopokAssets.Resource("CEGA.Shlyopok.music")))
            {
                if (new string(reader.ReadChars(4)) != "RIFF") throw new InvalidDataException("Invalid music header");
                reader.ReadInt32();
                if (new string(reader.ReadChars(4)) != "WAVE" || new string(reader.ReadChars(4)) != "fmt " ||
                    reader.ReadInt32() != 16 || reader.ReadUInt16() != 1 || reader.ReadUInt16() != 1 ||
                    reader.ReadInt32() != 24000 || reader.ReadInt32() != 48000 ||
                    reader.ReadUInt16() != 2 || reader.ReadUInt16() != 16 || new string(reader.ReadChars(4)) != "data")
                    throw new InvalidDataException("Expected mono 24 kHz PCM16 music");
                int bytes = reader.ReadInt32();
                if (bytes != 384000) throw new InvalidDataException("Invalid music duration");
                float[] samples = new float[bytes / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = reader.ReadInt16() / 32768f;
                AudioClip loaded = AudioClip.Create("CEGA Shlyopok original music", samples.Length, 1, 24000, false);
                if (loaded == null || !loaded.SetData(samples, 0))
                {
                    if (loaded != null) Destroy(loaded);
                    throw new InvalidOperationException("Could not load music samples");
                }
                clip = loaded;
                return clip;
            }
        }

        internal void Initialize(AudioSource original, string op)
        {
            AudioClip music = GetClip();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 1.2f;
            source.maxDistance = 12f;
            source.dopplerLevel = 0f;
            source.volume = ShlyopokPlugin.MusicVolume.Value;
            if (original != null) source.outputAudioMixerGroup = original.outputAudioMixerGroup;
            source.clip = music;
            if (isActiveAndEnabled) Play();
            // Play was requested. Actual audibility still depends on the listener and mixer.
            ShlyopokTrace.Result(op, "submitted", "music", "ready");
        }

        private void Play()
        {
            if (source == null || source.clip == null || source.isPlaying) return;
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsListening)
            {
                // Use the shared network clock so nearby players hear the same part of the loop.
                double seconds = network.ServerTime.Time % source.clip.length;
                source.timeSamples = Mathf.Clamp((int)(seconds * source.clip.frequency), 0, source.clip.samples - 1);
            }
            source.Play();
        }

        private void OnEnable() { Play(); }
        private void OnDisable() { if (source != null) source.Stop(); }
        internal static void DisposeClip()
        {
            if (clip != null) Destroy(clip);
            clip = null;
        }
    }
}
