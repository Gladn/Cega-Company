using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    internal static class VoiceProfile
    {
        private static ConfigEntry<float> maskedMin, maskedMax, otherMin, otherMax, sharedGap;
        private static ConfigEntry<bool> hideMasks;
        private static FieldInfo voiceField, enemyField;
        private static ManualLogSource log;
        private static float nextVoice;
        private static EnemyAI attempting;
        private static readonly HashSet<string> reported = new HashSet<string>();
        private sealed class Emitter { public AudioSource Source; }
        private sealed class MaskVisuals { public readonly List<Renderer> Renderers = new List<Renderer>(); }
        private static readonly ConditionalWeakTable<EnemyAI, Emitter> emitters = new ConditionalWeakTable<EnemyAI, Emitter>();
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, MaskVisuals> masks = new ConditionalWeakTable<MaskedPlayerEnemy, MaskVisuals>();

        internal static void Configure(ConfigFile config, ManualLogSource logger)
        {
            log = logger;
            maskedMin = config.Bind("Voices", "MaskedMinimumSeconds", 20f, "Minimum Masked voice attempt interval.");
            maskedMax = config.Bind("Voices", "MaskedMaximumSeconds", 45f, "Maximum Masked voice attempt interval.");
            otherMin = config.Bind("Voices", "OtherMinimumSeconds", 30f, "Minimum interval for other enabled creatures.");
            otherMax = config.Bind("Voices", "OtherMaximumSeconds", 70f, "Maximum interval for other enabled creatures.");
            sharedGap = config.Bind("Voices", "SharedMinimumGapSeconds", 10f, "Minimum gap between successful voice samples on this client.");
            hideMasks = config.Bind("Appearance", "HideMaskedMasks", true, "Hide only Masked mask renderers and glowing eyes, keeping the body and AI.");
        }

        internal static void Install(Harmony harmony, Type behaviour)
        {
            voiceField = AccessTools.Field(behaviour, "audioSource"); enemyField = AccessTools.Field(behaviour, "ai");
            Type persistent = AccessTools.TypeByName("SkinwalkersCompat.SkinwalkerModPersistent");
            MethodInfo sample = null;
            if (persistent != null) foreach (MethodInfo m in AccessTools.GetDeclaredMethods(persistent))
                if (m.Name == "TryGetSample" && m.GetParameters().Length == 2) sample = m;
            if (voiceField == null || enemyField == null || sample == null) throw new MissingMethodException("Skinwalkers voice profile targets changed.");
            harmony.Patch(AccessTools.Method(behaviour, "Initialize"), postfix: new HarmonyMethod(typeof(VoiceProfile), "AttachVoice"));
            harmony.Patch(AccessTools.Method(behaviour, "AttemptPlaySound"), prefix: new HarmonyMethod(typeof(VoiceProfile), "BeforeAttempt"), postfix: new HarmonyMethod(typeof(VoiceProfile), "AfterAttempt"));
            harmony.Patch(sample, postfix: new HarmonyMethod(typeof(VoiceProfile), "SampleTaken"));
            foreach (string method in new string[] { "Update", "SetMaskType", "SetMaskGlow", "SetVisibilityOfMaskedEnemy" })
                harmony.Patch(AccessTools.Method(typeof(MaskedPlayerEnemy), method), postfix: new HarmonyMethod(typeof(VoiceProfile), "HideMaskVisuals"));
        }

        internal static float Delay(bool masked)
        {
            float min = masked ? maskedMin.Value : otherMin.Value;
            float max = masked ? maskedMax.Value : otherMax.Value;
            if (float.IsNaN(min) || float.IsInfinity(min)) min = masked ? 20f : 30f;
            if (float.IsNaN(max) || float.IsInfinity(max)) max = masked ? 45f : 70f;
            min = Math.Max(5f, Math.Min(300f, min)); max = Math.Max(min, Math.Min(300f, max));
            return UnityEngine.Random.Range(min, max);
        }

        private static void AttachVoice(object __instance, EnemyAI __0) { EnsureVoice(__instance, __0); }
        private static void EnsureVoice(object behaviour, EnemyAI enemy)
        {
            if (enemy == null) return;
            Emitter emitter = emitters.GetValue(enemy, delegate(EnemyAI key) { return new Emitter(); });
            if (emitter.Source == null)
            {
                GameObject child = new GameObject("CEGA Creature Voice"); child.transform.SetParent(enemy.transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false; source.loop = false; source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 2f; source.maxDistance = 30f; source.volume = 0.8f;
                if (enemy.creatureVoice != null) source.outputAudioMixerGroup = enemy.creatureVoice.outputAudioMixerGroup;
                emitter.Source = source;
            }
            voiceField.SetValue(behaviour, emitter.Source);
        }
        private static bool BeforeAttempt(object __instance)
        {
            attempting = null;
            if (Time.time < nextVoice) return false;
            EnemyAI enemy = enemyField.GetValue(__instance) as EnemyAI;
            if (enemy == null) return false;
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.localPlayerController == null) return false;
            Transform listener = round.localPlayerController.isPlayerDead
                ? (round.spectateCamera == null ? null : round.spectateCamera.transform)
                : round.localPlayerController.transform;
            // Do not consume the shared recording pool/cooldown for a creature
            // outside this emitter's audible range (upstream allows 100 metres).
            if (listener == null || (enemy.transform.position - listener.position).sqrMagnitude > 900f) return false;
            EnsureVoice(__instance, enemy); attempting = enemy; return true;
        }
        private static void AfterAttempt() { attempting = null; }
        private static void SampleTaken(bool __result)
        {
            if (!__result || attempting == null) return;
            float gap = sharedGap.Value;
            if (float.IsNaN(gap) || float.IsInfinity(gap)) gap = 10f;
            nextVoice = Time.time + Math.Max(0f, Math.Min(60f, gap));
            string name = attempting.GetType().FullName;
            if (reported.Add(name)) log.LogInfo("Player voice sample used by creature: " + name);
        }

        private static void HideMaskVisuals(MaskedPlayerEnemy __instance)
        {
            if (!hideMasks.Value || __instance == null) return;
            MaskVisuals visuals = masks.GetValue(__instance, delegate(MaskedPlayerEnemy enemy)
            {
                MaskVisuals result = new MaskVisuals();
                if (enemy.maskTypes != null) foreach (GameObject mask in enemy.maskTypes)
                    if (mask != null) result.Renderers.AddRange(mask.GetComponentsInChildren<Renderer>(true));
                return result;
            });
            foreach (Renderer renderer in visuals.Renderers) if (renderer != null && renderer.enabled) renderer.enabled = false;
            if (__instance.maskEyesGlow != null) foreach (MeshRenderer eye in __instance.maskEyesGlow) if (eye != null) eye.enabled = false;
            if (__instance.maskEyesGlowLight != null) __instance.maskEyesGlowLight.enabled = false;
        }
    }
}
