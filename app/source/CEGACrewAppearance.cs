using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    internal static class CrewAppearance
    {
        private static MethodInfo cloneCosmetics;
        private static object cosmeticParent;
        private const float RetryInterval = 0.5f;
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, Mark> natural = new ConditionalWeakTable<MaskedPlayerEnemy, Mark>();
        private sealed class Mark
        {
            public PlayerControllerB Player;
            public ulong ConnectionId;
            public int PlayerSlot;
            public float NextAttempt;
            public bool Finished;
        }

        internal static void Install(Harmony harmony)
        {
            Type cosmetics = AccessTools.TypeByName("MoreCompany.CosmeticPatches");
            cloneCosmetics = cosmetics == null ? null : AccessTools.Method(cosmetics, "CloneCosmeticsToNonPlayer");
            if (cloneCosmetics == null || cloneCosmetics.ReturnType != typeof(bool) || cloneCosmetics.GetParameters().Length != 4)
                throw new MissingMethodException("MoreCompany cosmetic copy for a masked enemy was not found.");
            cosmeticParent = Enum.ToObject(cloneCosmetics.GetParameters()[0].ParameterType, 2);
            MethodInfo start = AccessTools.Method(typeof(MaskedPlayerEnemy), "Start");
            if (start == null) throw new MissingMethodException("MaskedPlayerEnemy.Start was not found.");
            HarmonyMethod copy = new HarmonyMethod(typeof(CrewAppearance), "CopyCrew");
            harmony.Patch(start, prefix: new HarmonyMethod(typeof(CrewAppearance), "RememberNatural"), postfix: copy);
            MethodInfo update = AccessTools.Method(typeof(MaskedPlayerEnemy), "Update");
            if (update == null) throw new MissingMethodException("MaskedPlayerEnemy.Update was not found.");
            harmony.Patch(update, postfix: copy);
        }

        private static void RememberNatural(MaskedPlayerEnemy __instance)
        {
            if (__instance != null && __instance.mimickingPlayer == null)
                natural.GetValue(__instance, delegate(MaskedPlayerEnemy key) { return new Mark(); });
        }

        [HarmonyPriority(Priority.Last)]
        private static void CopyCrew(MaskedPlayerEnemy __instance)
        {
            Mark mark;
            if (__instance == null || __instance.isEnemyDead || __instance.mimickingPlayer != null ||
                !natural.TryGetValue(__instance, out mark) || mark.Finished || Time.unscaledTime < mark.NextAttempt) return;
            mark.NextAttempt = Time.unscaledTime + RetryInterval;
            if (ReferenceEquals(mark.Player, null))
            {
                PlayerControllerB player = ChoosePlayer(__instance);
                if (player == null) return;
                if (player.currentSuitID >= 0) __instance.SetSuit(player.currentSuitID);
                mark.Player = player;
                mark.ConnectionId = player.actualClientId;
                mark.PlayerSlot = unchecked((int)player.playerClientId);
                bool localPlayer = false;
                StartOfRound round = StartOfRound.Instance;
                if (round != null && round.localPlayerController != null)
                    localPlayer = player.playerClientId == round.localPlayerController.playerClientId;
                VoiceLibrary.NoteMimic(__instance.GetInstanceID(), localPlayer);
            }
            if (mark.Player == null || mark.Player.actualClientId != mark.ConnectionId)
            {
                mark.Finished = true;
                return;
            }
            Transform model = ((Component)__instance).transform.Find("ScavengerModel");
            Transform root = model == null ? null : model.Find("metarig");
            if (root == null) return;
            // MoreCompany returns false until the selected player's cosmetic list arrives.
            if (!(bool)cloneCosmetics.Invoke(null, new object[] { cosmeticParent, root, mark.PlayerSlot, false })) return;
            __instance.skinnedMeshRenderers = ((Component)__instance).GetComponentsInChildren<SkinnedMeshRenderer>();
            __instance.meshRenderers = ((Component)__instance).GetComponentsInChildren<MeshRenderer>();
            mark.Finished = true;
        }

        private static PlayerControllerB ChoosePlayer(MaskedPlayerEnemy mimic)
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return null;
            PlayerControllerB[] players = round.allPlayerScripts;
            bool[] crew = new bool[players.Length];
            for (int i = 0; i < players.Length; i++)
                crew[i] = players[i] != null && players[i].isPlayerControlled;
            int index = CrewLook.Choose(round.randomMapSeed, unchecked((int)mimic.NetworkObjectId), crew);
            return index < 0 ? null : players[index];
        }
    }
}
