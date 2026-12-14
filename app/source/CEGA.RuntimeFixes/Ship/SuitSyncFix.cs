using GameNetcodeStuff;
using HarmonyLib;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CEGACompany
{
    internal static class SuitSyncFix
    {
        private static MonoBehaviour coroutineHost;
        private static readonly Dictionary<int, UnlockableSuit> queuedSuits = new Dictionary<int, UnlockableSuit>();

        internal static void Shutdown()
        {
            queuedSuits.Clear();
            coroutineHost = null;
        }

        internal static void Install(Harmony harmony, MonoBehaviour host)
        {
            RpcExecution.Validate();
            coroutineHost = host;
            PatchTarget.Apply(harmony, typeof(SuitSyncFix), PatchTarget.RequireMethod(typeof(UnlockableSuit), "SwitchSuitClientRpc"), "SuitReadyOrDefer");
        }

        private static bool SuitReadyOrDefer(UnlockableSuit __instance, int __0)
        {
            if (!RpcExecution.Receiving(__instance) || SuitReady(__instance, __0)) return true;
            if (__0 < 0) return false;
            queuedSuits[__0] = __instance;
            (coroutineHost != null ? coroutineHost : __instance).StartCoroutine(WaitForSuit(__instance, __0)); return false;
        }
        private static bool SuitReady(UnlockableSuit suit, int player)
        {
            StartOfRound round = StartOfRound.Instance;
            if (suit == null || round == null || round.allPlayerScripts == null || player < 0 || player >= round.allPlayerScripts.Length || GameNetworkManager.Instance == null || GameNetworkManager.Instance.localPlayerController == null || round.unlockablesList == null || round.unlockablesList.unlockables == null || suit.suitID < 0 || suit.suitID >= round.unlockablesList.unlockables.Count) return false;
            PlayerControllerB target = round.allPlayerScripts[player];
            if (target == null || !suit.IsSpawned) return false;
            if (target == GameNetworkManager.Instance.localPlayerController) return true; // original RPC ignores the local player's echo
            return target.thisPlayerModel != null && target.thisPlayerModelLOD1 != null && target.thisPlayerModelLOD2 != null && target.thisPlayerModelArms != null && target.movementAudio != null && target.headCostumeContainer != null && target.lowerTorsoCostumeContainer != null;
        }
        private static IEnumerator WaitForSuit(UnlockableSuit suit, int player)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            UnlockableSuit latest;
            while (suit != null && suit.IsSpawned && Time.realtimeSinceStartup < deadline && queuedSuits.TryGetValue(player, out latest) && latest == suit)
            {
                if (SuitReady(suit, player))
                {
                    queuedSuits.Remove(player);
                    if (GameNetworkManager.Instance.localPlayerController != StartOfRound.Instance.allPlayerScripts[player])
                        UnlockableSuit.SwitchSuitForPlayer(StartOfRound.Instance.allPlayerScripts[player], suit.suitID, false);
                    yield break;
                }
                yield return null;
            }
            if (queuedSuits.TryGetValue(player, out latest) && latest == suit)
            { queuedSuits.Remove(player); FixLog.Warn("suit:" + player, "Suit update expired while the target player or suit data was unavailable (slot " + player + ")."); }
        }
    }
}
