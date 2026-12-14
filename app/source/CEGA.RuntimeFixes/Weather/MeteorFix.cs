using HarmonyLib;

namespace CEGACompany
{
    internal static class MeteorFix
    {
        internal static void Install(Harmony harmony)
        {
            PatchTarget.Apply(harmony, typeof(MeteorFix), PatchTarget.RequireMethod(typeof(MeteorShowers), "Update"), "PrepareMeteorFrame");
            PatchTarget.Apply(harmony, typeof(MeteorFix), PatchTarget.RequireMethod(typeof(MeteorShowers), "MeteorUpdate"), "ValidMeteor");
        }

        private static bool PrepareMeteorFrame(MeteorShowers __instance)
        {
            if (!MeteorContextReady()) return false;
            if (__instance.meteors != null) __instance.meteors.RemoveAll(delegate(Meteor m) { return m == null || m.phase == 4; });
            return true;
        }
        private static bool MeteorContextReady()
        { return TimeOfDay.Instance != null && RoundManager.Instance != null && RoundManager.Instance.mapPropsContainer != null && StartOfRound.Instance != null && StartOfRound.Instance.audioListener != null && GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController != null; }
        private static bool ValidMeteor(Meteor __0)
        {
            if (__0 == null || !MeteorContextReady() || __0.phase == 4) return false;
            if (__0.phase > 0 && (__0.meteorObject == null || __0.fireParticle == null || __0.fireParticle2 == null))
            {
                if (__0.distantSprite != null) UnityEngine.Object.Destroy(__0.distantSprite);
                if (__0.meteorObject != null) UnityEngine.Object.Destroy(__0.meteorObject);
                __0.phase = 4;
                FixLog.Warn("meteor", "Retired a stale meteor whose scene objects were destroyed; active meteors remain enabled.");
                return false;
            }
            return true;
        }
    }
}
