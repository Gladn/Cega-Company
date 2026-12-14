using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace CEGACompany
{
    internal static class EmoteCameraFix
    {
        private static Type emoteType;

        internal static void Install(Harmony harmony)
        {
            emoteType = PatchTarget.RequireType("TooManyEmotes.Patches.ThirdPersonEmoteController");
            PatchTarget.Apply(harmony, typeof(EmoteCameraFix), PatchTarget.RequireMethod(emoteType, "OnStopCustomEmoteLocal"), "CanStopEmote");
        }

        private static bool CanStopEmote()
        {
            var manager = GameNetworkManager.Instance;
            var player = manager == null ? null : manager.localPlayerController;
            if (StartOfRound.Instance != null && player != null && player.thisPlayerModel != null && player.thisPlayerModelArms != null && player.ItemSlots != null && StaticObject("localPlayerCameraContainer") != null && StaticObject("gameplayCamera") != null && StaticObject("emoteCameraPivot") != null) return true;
            PatchTarget.RequireField(emoteType, "isPerformingEmote").SetValue(null, false);
            Camera camera = StaticObject("emoteCamera") as Camera;
            if (camera != null) camera.enabled = false;
            return false;
        }
        private static UnityEngine.Object StaticObject(string name)
        {
            FieldInfo field = AccessTools.Field(emoteType, name);
            if (field != null) return field.GetValue(null) as UnityEngine.Object;
            PropertyInfo property = AccessTools.Property(emoteType, name);
            return property == null ? null : property.GetValue(null, null) as UnityEngine.Object;
        }
    }
}
