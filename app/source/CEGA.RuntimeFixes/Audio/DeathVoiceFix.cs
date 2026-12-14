using GameNetcodeStuff;
using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace CEGACompany
{
    internal static class DeathVoiceFix
    {
        private static FieldInfo deathVoicePlayer;

        internal static void Install(Harmony harmony)
        {
            Type config = PatchTarget.RequireType("MoreScreams.Patches.AudioConfig");
            deathVoicePlayer = PatchTarget.RequireField(config, "playerControllerB");
            PatchTarget.Apply(harmony, typeof(DeathVoiceFix), PatchTarget.RequireMethod(config, "get_DeadBodyT"), "DeathVoiceBody");
            PatchTarget.Apply(harmony, typeof(DeathVoiceFix), PatchTarget.RequireMethod(config, "get_AudioSourceT"), "DeathVoiceSource");
            PatchTarget.Apply(harmony, typeof(DeathVoiceFix), PatchTarget.RequireMethod(config, "get_IsAliveOrShuttedUp"), "DeathVoicePlayerPresent");
            Type effects = PatchTarget.RequireType("MoreScreams.Patches.UpdatePlayerVoiceEffectsPatch");
            PatchTarget.Apply(harmony, typeof(DeathVoiceFix), PatchTarget.RequireMethod(effects, "Prefix"), "DeathVoiceHudReady");
        }

        private static PlayerControllerB DeathVoicePlayer(object config)
        {
            return deathVoicePlayer.GetValue(config) as PlayerControllerB;
        }

        private static bool DeathVoiceBody(object __instance, ref Transform __result)
        {
            var player = DeathVoicePlayer(__instance);
            if (player != null && player.deadBody != null) return true;
            __result = null;
            return false;
        }

        private static bool DeathVoiceSource(object __instance, ref Transform __result)
        {
            var player = DeathVoicePlayer(__instance);
            if (player != null && player.currentVoiceChatAudioSource != null) return true;
            __result = null;
            return false;
        }

        private static bool DeathVoicePlayerPresent(object __instance, ref bool __result)
        {
            if (DeathVoicePlayer(__instance) != null) return true;
            __result = true;
            return false;
        }

        private static bool DeathVoiceHudReady() { return HUDManager.Instance != null && SoundManager.Instance != null; }
    }
}
