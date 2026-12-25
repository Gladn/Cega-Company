using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace Cega.SoloAdmin
{
    internal static class SoloPatches
    {
        internal static bool GodMode;

        public static bool DamagePrefix(PlayerControllerB __instance)
        {
            return !(GodMode && SoloAuthority.CanAffect(__instance));
        }

        public static bool InputPrefix(PlayerControllerB __instance)
        {
            return !(SoloMovement.PanelOpen && SoloAuthority.CanAffect(__instance));
        }

        public static bool MenuPrefix(PlayerControllerB __instance)
        {
            if (!SoloMovement.PanelOpen || !SoloAuthority.CanAffect(__instance)) return true;
            SoloAdminPlugin.CloseFromGame();
            return false;
        }

        public static IEnumerable<CodeInstruction> MoveTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            MethodInfo original = AccessTools.Method(typeof(CharacterController), "Move", new Type[] { typeof(Vector3) });
            MethodInfo replacement = AccessTools.Method(typeof(SoloMovement), "Move");
            int count = 0;
            foreach (CodeInstruction code in codes)
                if (code.Calls(original)) count++;
            SoloMovement.Available = count == 1 && replacement != null;
            if (!SoloMovement.Available) return codes;
            foreach (CodeInstruction code in codes)
            {
                if (!code.Calls(original)) continue;
                code.opcode = OpCodes.Call;
                code.operand = replacement;
            }
            return codes;
        }

        internal static void Install(Harmony harmony)
        {
            var damage = new HarmonyMethod(typeof(SoloPatches), "DamagePrefix");
            foreach (string name in new string[] { "DamagePlayer", "KillPlayer" })
            {
                MethodInfo method = AccessTools.Method(typeof(PlayerControllerB), name);
                if (method == null) throw new MissingMethodException(typeof(PlayerControllerB).FullName, name);
                harmony.Patch(method, prefix: damage);
            }
            MethodInfo update = AccessTools.Method(typeof(PlayerControllerB), "Update");
            if (update == null) throw new MissingMethodException(typeof(PlayerControllerB).FullName, "Update");
            harmony.Patch(update, transpiler: new HarmonyMethod(typeof(SoloPatches), "MoveTranspiler"));
            MethodInfo menu = AccessTools.Method(typeof(PlayerControllerB), "OpenMenu_performed");
            if (menu != null) harmony.Patch(menu, prefix: new HarmonyMethod(typeof(SoloPatches), "MenuPrefix"));
            // These callbacks otherwise still receive clicks and movement while the panel is open.
            foreach (string name in new string[] { "Look_performed", "Interact_performed", "ActivateItem_performed",
                "QEItemInteract_performed", "Discard_performed", "ScrollMouse_performed", "Jump_performed",
                "Crouch_performed", "UseUtilitySlot_performed", "ItemSecondaryUse_performed", "ItemTertiaryUse_performed" })
            {
                MethodInfo method = AccessTools.Method(typeof(PlayerControllerB), name);
                if (method != null) harmony.Patch(method, prefix: new HarmonyMethod(typeof(SoloPatches), "InputPrefix"));
            }
        }
    }
}
