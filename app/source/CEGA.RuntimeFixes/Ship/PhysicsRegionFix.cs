using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    internal static class PhysicsRegionFix
    {
        internal static void Install(Harmony harmony)
        {
            PatchTarget.Apply(harmony, typeof(PhysicsRegionFix), PatchTarget.RequireMethod(typeof(PlayerPhysicsRegion), "OnDestroy"), "KeepDestroyedPlayers");
        }

        // Closing the game destroys player objects before their physics regions.
        // The original method then touches those transforms and Unity treats the
        // resulting exception as a crash, which stalls the exit.
        private static bool KeepDestroyedPlayers(PlayerPhysicsRegion __instance)
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null)
            {
                __instance.disablePhysicsRegion = true;
                return false;
            }
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                if (round.allPlayerScripts[i] == null)
                {
                    __instance.disablePhysicsRegion = true;
                    if (round.CurrentPlayerPhysicsRegions != null) round.CurrentPlayerPhysicsRegions.Remove(__instance);
                    return false;
                }
            }
            return true;
        }
    }
}
