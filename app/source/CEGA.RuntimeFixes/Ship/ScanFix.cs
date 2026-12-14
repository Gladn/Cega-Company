using HarmonyLib;

namespace CEGACompany
{
    internal static class ScanFix
    {
        internal static void Install(Harmony harmony)
        {
            PatchTarget.Apply(harmony, typeof(ScanFix), PatchTarget.RequireMethod(typeof(HUDManager), "CanPlayerScan"), "CanScanSafely");
        }

        private static bool CanScanSafely(HUDManager __instance, ref bool __result)
        {
            if (__instance != null && GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController != null) return true;
            __result = false; return false;
        }
    }
}
