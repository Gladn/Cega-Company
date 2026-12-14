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
        private static readonly ConditionalWeakTable<MaskedPlayerEnemy, Mark> natural = new ConditionalWeakTable<MaskedPlayerEnemy, Mark>();
        private sealed class Mark { public bool Applied; }

        internal static void Install(Harmony harmony)
        {
            Type cosmetics = AccessTools.TypeByName("MoreCompany.CosmeticPatches");
            cloneCosmetics = cosmetics == null ? null : AccessTools.Method(cosmetics, "CloneCosmeticsToNonPlayer");
            if (cloneCosmetics == null || cloneCosmetics.GetParameters().Length != 4)
                throw new MissingMethodException("MoreCompany cosmetic copy for a masked enemy was not found.");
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
            if (__instance == null || !natural.TryGetValue(__instance, out mark) || mark.Applied) return;
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return;
            PlayerControllerB[] players = round.allPlayerScripts;
            bool[] crew = new bool[players.Length];
            for (int i = 0; i < players.Length; i++)
                crew[i] = players[i] != null && players[i].isPlayerControlled;
            int index = CrewLook.Choose(round.randomMapSeed, unchecked((int)__instance.NetworkObjectId), crew);
            if (index < 0) return;
            PlayerControllerB player = players[index];
            if (player.currentSuitID >= 0) __instance.SetSuit(player.currentSuitID);
            Transform model = ((Component)__instance).transform.Find("ScavengerModel");
            Transform root = model == null ? null : model.Find("metarig");
            if (root == null) return;
            ParameterInfo[] parameters = cloneCosmetics.GetParameters();
            object parent = Enum.ToObject(parameters[0].ParameterType, 2);
            cloneCosmetics.Invoke(null, new object[] { parent, root, unchecked((int)player.playerClientId), false });
            __instance.skinnedMeshRenderers = ((Component)__instance).GetComponentsInChildren<SkinnedMeshRenderer>();
            __instance.meshRenderers = ((Component)__instance).GetComponentsInChildren<MeshRenderer>();
            mark.Applied = true;
        }
    }
}
