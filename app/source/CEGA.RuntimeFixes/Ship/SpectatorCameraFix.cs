using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace CEGACompany
{
    internal static class SpectatorCameraFix
    {
        internal static void Install(Harmony harmony)
        {
            PatchTarget.Apply(harmony, typeof(SpectatorCameraFix), PatchTarget.RequireMethod(typeof(StartOfRound), "SwitchCamera"), "ValidCamera", null, "SafeCameraCleanup");
        }

        private static bool ValidCamera(Camera __0) { return __0 != null; }
        private static IEnumerable<CodeInstruction> SafeCameraCleanup(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo weather = AccessTools.Method(typeof(StormyWeather), "SwitchCamera");
            MethodInfo enabled = AccessTools.PropertySetter(typeof(Behaviour), "enabled");
            int weatherCalls = 0, enableCalls = 0;
            foreach (CodeInstruction i in instructions)
            {
                if (i.Calls(weather)) { i.opcode = OpCodes.Call; i.operand = AccessTools.Method(typeof(SpectatorCameraFix), "SwitchWeatherCamera"); weatherCalls++; }
                else if (i.Calls(enabled)) { i.opcode = OpCodes.Call; i.operand = AccessTools.Method(typeof(SpectatorCameraFix), "SetCameraEnabled"); enableCalls++; }
                yield return i;
            }
            if (weatherCalls != 1 || enableCalls != 2) throw new InvalidProgramException("Unexpected camera switch implementation.");
        }
        private static void SwitchWeatherCamera(StormyWeather weather, Camera camera) { if (weather != null && camera != null) weather.SwitchCamera(camera); }
        private static void SetCameraEnabled(Behaviour camera, bool value) { if (camera != null) camera.enabled = value; }
    }
}
