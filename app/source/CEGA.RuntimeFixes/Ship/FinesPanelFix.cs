using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace CEGACompany
{
    internal static class FinesRoster
    {
        internal static bool Occupied(bool isLocal, bool disconnected, bool controlled, bool dead)
        {
            if (isLocal) return true;
            if (disconnected) return false;
            return controlled || dead;
        }

        internal static string Filter(string text, string[] hiddenNames)
        {
            if (string.IsNullOrEmpty(text) || hiddenNames == null || hiddenNames.Length == 0) return text;
            string[] lines = text.Replace("\r", "").Split('\n');
            var kept = new List<string>();
            int removed = 0;
            bool keptPlayer = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string visible = Visible(lines[i]);
                if (IsHiddenLine(visible, hiddenNames))
                {
                    removed++;
                    continue;
                }
                if (IsPlayerLine(visible)) keptPlayer = true;
                kept.Add(lines[i]);
            }
            if (!keptPlayer)
            {
                for (int i = kept.Count - 1; i >= 0; i--)
                {
                    string visible = Visible(kept[i]);
                    if (visible.IndexOf("Peak Insanity", StringComparison.OrdinalIgnoreCase) < 0 &&
                        visible.IndexOf("Пик безумия", StringComparison.Ordinal) < 0) continue;
                    kept.RemoveAt(i);
                    removed++;
                }
            }
            if (removed == 0) return text;
            return string.Join("\n", kept.ToArray());
        }

        private static bool IsPlayerLine(string visible)
        {
            if (string.IsNullOrEmpty(visible) || !visible.EndsWith("%")) return false;
            if (visible.IndexOf("casualt", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return visible.IndexOf(':') >= 0;
        }

        private static bool IsHiddenLine(string visible, string[] hiddenNames)
        {
            for (int i = 0; i < hiddenNames.Length; i++)
            {
                string name = hiddenNames[i];
                if (string.IsNullOrEmpty(name)) continue;
                if (visible.StartsWith(name + ":", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static string Visible(string line)
        {
            if (string.IsNullOrEmpty(line)) return string.Empty;
            var visible = new System.Text.StringBuilder(line.Length);
            bool tag = false;
            for (int i = 0; i < line.Length; i++)
            {
                char character = line[i];
                if (character == '<')
                {
                    tag = true;
                    continue;
                }
                if (character == '>')
                {
                    tag = false;
                    continue;
                }
                if (!tag) visible.Append(character);
            }
            return visible.ToString().Trim();
        }
    }

    internal static class FinesPanelFix
    {
        private static int fittedObject;
        private static float designSize = -1f;

        internal static void Install(Harmony harmony)
        {
            PatchTarget.Apply(harmony, typeof(FinesPanelFix),
                PatchTarget.RequireMethod(typeof(HUDManager), "ApplyPenalty"),
                postfix: "TrimEmptySlots");
        }

        // Insanity appends every MoreCompany slot at the default priority.
        // This postfix runs after that append and keeps the amount-due line clear.
        [HarmonyPriority(Priority.Last)]
        private static void TrimEmptySlots(HUDManager __instance)
        {
            if (__instance == null || __instance.statsUIElements == null) return;
            TextMeshProUGUI body = __instance.statsUIElements.penaltyAddition;
            if (body == null) return;
            string filtered = FinesRoster.Filter(body.text, HiddenNames());
            if (filtered != body.text) body.text = filtered;
            FitAboveDue(body, __instance.statsUIElements.penaltyTotal);
        }

        private static string[] HiddenNames()
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return new string[0];
            PlayerControllerB local = round.localPlayerController;
            var occupied = new List<string>();
            var empty = new List<string>();
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (player == null || string.IsNullOrEmpty(player.playerUsername)) continue;
                bool isLocal = local != null && player == local;
                if (FinesRoster.Occupied(isLocal, player.disconnectedMidGame, player.isPlayerControlled, player.isPlayerDead))
                    occupied.Add(player.playerUsername);
                else
                    empty.Add(player.playerUsername);
            }
            var hidden = new List<string>();
            for (int i = 0; i < empty.Count; i++)
            {
                if (!HasName(occupied, empty[i])) hidden.Add(empty[i]);
            }
            return hidden.ToArray();
        }

        private static bool HasName(List<string> names, string name)
        {
            for (int i = 0; i < names.Count; i++)
            {
                if (string.Equals(names[i], name, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void FitAboveDue(TextMeshProUGUI body, TextMeshProUGUI due)
        {
            if (due == null || body.rectTransform == null || due.rectTransform == null || body.transform == null) return;
            int id = body.GetInstanceID();
            if (id != fittedObject)
            {
                fittedObject = id;
                designSize = body.fontSize;
            }
            if (designSize <= 0f) return;
            body.enableAutoSizing = false;
            body.overflowMode = TextOverflowModes.Overflow;
            body.fontSize = designSize;
            body.ForceMeshUpdate(false, false);
            float scale = body.transform.lossyScale.y;
            if (scale < 0f) scale = -scale;
            if (scale < 0.0001f) return;
            Vector3[] bodyCorners = new Vector3[4];
            Vector3[] dueCorners = new Vector3[4];
            body.rectTransform.GetWorldCorners(bodyCorners);
            due.rectTransform.GetWorldCorners(dueCorners);
            float room = bodyCorners[1].y - dueCorners[1].y - 6f * scale;
            if (room <= 8f * scale) return;
            float needed = body.preferredHeight * scale;
            if (needed <= room) return;
            float size = designSize * (room / needed);
            if (size < 10f) size = 10f;
            body.fontSize = size;
            body.ForceMeshUpdate(false, false);
            if (body.preferredHeight * scale > room) body.overflowMode = TextOverflowModes.Truncate;
        }
    }
}
