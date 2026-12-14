using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;

namespace CEGACompany
{
    internal static class PlayerEmotePatch
    {
        private static readonly List<int> used = new List<int>();
        private static FieldInfo performingField;
        private static FieldInfo activeField;
        private static FieldInfo idField;
        private static FieldInfo catalogField;

        internal static void Install(Harmony harmony)
        {
            Type patcher = AccessTools.TypeByName("TooManyEmotes.Patches.MaskedEnemyPatcher");
            Type player = AccessTools.TypeByName("TooManyEmotes.EmoteControllerPlayer");
            Type emote = AccessTools.TypeByName("TooManyEmotes.UnlockableEmote");
            if (patcher == null || player == null || emote == null) return;
            MethodInfo chance = AccessTools.Method(patcher, "CalculateShouldEmoteChance");
            MethodInfo pick = AccessTools.Method(patcher, "GetRandomUnlockedEmote");
            MethodInfo play = AccessTools.Method(patcher, "PerformEmoteAfterDelay");
            MethodInfo perform = AccessTools.Method(player, "PerformEmote", new Type[] { emote, typeof(int), typeof(bool) });
            MethodInfo shutdown = AccessTools.Method(typeof(NetworkManager), "Shutdown");
            if (chance == null || pick == null || play == null || perform == null || shutdown == null)
                throw new MissingMethodException("TooManyEmotes masked emote API was not found.");
            harmony.Patch(chance, postfix: new HarmonyMethod(typeof(PlayerEmotePatch), "RequireSeen"));
            harmony.Patch(pick, postfix: new HarmonyMethod(typeof(PlayerEmotePatch), "Limit"));
            harmony.Patch(play, prefix: new HarmonyMethod(typeof(PlayerEmotePatch), "KeepListed"));
            harmony.Patch(perform, postfix: new HarmonyMethod(typeof(PlayerEmotePatch), "Remember"));
            harmony.Patch(shutdown, postfix: new HarmonyMethod(typeof(PlayerEmotePatch), "Clear"));
        }

        private static void RequireSeen(ref bool __result)
        {
            if (used.Count == 0) __result = false;
        }

        private static void Limit(ref object __result)
        {
            int[] seen = used.ToArray();
            int proposed = Id(__result);
            int picked = PlayerEmote.Pick(proposed, seen, proposed);
            if (picked < 0) { __result = null; return; }
            if (picked == proposed) return;
            object emote = Find(picked);
            if (emote != null) __result = emote;
            else __result = null;
        }

        private static bool KeepListed(object __0)
        {
            return __0 != null;
        }

        private static void Remember(object __instance)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (__instance == null || manager == null || !manager.IsServer) return;
            if (performingField == null) performingField = AccessTools.Field(__instance.GetType(), "performingEmote");
            if (activeField == null) activeField = AccessTools.Field(__instance.GetType(), "isPerformingEmote");
            if (performingField == null || activeField == null) return;
            object active = activeField.GetValue(__instance);
            if (!(active is bool) || !(bool)active) return;
            PlayerEmote.Remember(used, Id(performingField.GetValue(__instance)));
        }

        private static void Clear()
        {
            used.Clear();
        }

        private static int Id(object emote)
        {
            if (emote == null) return -1;
            if (idField == null || idField.DeclaringType != emote.GetType()) idField = AccessTools.Field(emote.GetType(), "emoteId");
            if (idField == null) return -1;
            object value = idField.GetValue(emote);
            return value is int ? (int)value : -1;
        }

        private static object Find(int emoteId)
        {
            if (catalogField == null)
            {
                Type manager = AccessTools.TypeByName("TooManyEmotes.EmotesManager");
                catalogField = manager == null ? null : AccessTools.Field(manager, "allUnlockableEmotes");
            }
            if (catalogField == null) return null;
            IEnumerable catalog = catalogField.GetValue(null) as IEnumerable;
            if (catalog == null) return null;
            foreach (object emote in catalog) if (Id(emote) == emoteId) return emote;
            return null;
        }
    }
}
