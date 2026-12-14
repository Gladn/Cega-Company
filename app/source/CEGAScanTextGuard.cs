using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using XUnity.AutoTranslator.Plugin.Core;

namespace CEGACompany
{
    internal static class ScanTextGuard
    {
        internal static void Install(Harmony harmony, ManualLogSource log)
        {
            try
            {
                MethodInfo awake = AccessTools.DeclaredMethod(typeof(HUDManager), "Awake", Type.EmptyTypes);
                if (awake == null) throw new MissingMethodException("HUDManager", "Awake");
                harmony.Patch(awake, postfix: new HarmonyMethod(typeof(ScanTextGuard), "IgnoreTotalValueText"));
            }
            catch (Exception error)
            {
                log.LogWarning("Scan total text guard hook HUDManager.Awake: " + error.Message);
            }
        }

        private static void IgnoreTotalValueText(HUDManager __instance)
        {
            ITranslator translator = AutoTranslator.Default;
            if (translator != null && __instance != null && __instance.totalValueText != null)
                translator.IgnoreTextComponent(__instance.totalValueText);
        }
    }
}
