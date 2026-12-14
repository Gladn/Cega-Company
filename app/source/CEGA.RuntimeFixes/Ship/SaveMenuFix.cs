using BepInEx.Logging;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace CEGACompany
{
    internal static class SaveMenuFix
    {
        private static ManualLogSource log;
        private static readonly HashSet<string> reported = new HashSet<string>();

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            Type saves = PatchTarget.RequireType("LCBetterSaves.Plugin");
            MethodInfo init = PatchTarget.RequireMethod(saves, "InitializeBetterSaves");
            foreach (Type type in saves.Assembly.GetTypes())
                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
                    if (!method.IsAbstract && !method.ContainsGenericParameters && method.GetMethodBody() != null)
                        PatchTarget.Apply(harmony, typeof(SaveMenuFix), method, transpiler: "FindInactiveMenuObjects");
            PatchTarget.Apply(harmony, typeof(SaveMenuFix), init, "SaveMenuReady");
        }

        private static IEnumerable<CodeInstruction> FindInactiveMenuObjects(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.Method(typeof(GameObject), "Find", new Type[] { typeof(string) });
            MethodInfo replacement = AccessTools.Method(typeof(SaveMenuFix), "FindMenuObject");
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(original))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                }
                yield return instruction;
            }
        }

        public static GameObject FindMenuObject(string path)
        {
            GameObject active = GameObject.Find(path);
            if (active != null || string.IsNullOrEmpty(path)) return active;
            // GameObject.Find ignores inactive host/delete panels. Search only loaded
            // menu scenes, never asset-bundle prefabs or another application's UI.
            string normalized = path.TrimStart('/');
            int separator = normalized.IndexOf('/');
            string rootName = separator < 0 ? normalized : normalized.Substring(0, separator);
            string relative = separator < 0 ? "" : normalized.Substring(separator + 1);
            foreach (MenuManager menu in Resources.FindObjectsOfTypeAll<MenuManager>())
            {
                if (menu == null || !menu.gameObject.scene.IsValid() || !menu.gameObject.scene.isLoaded) continue;
                foreach (GameObject root in menu.gameObject.scene.GetRootGameObjects())
                {
                    if (root.name != rootName) continue;
                    Transform child = relative.Length == 0 ? root.transform : root.transform.Find(relative);
                    if (child != null) return child.gameObject;
                }
            }
            return null;
        }

        private static bool SaveMenuReady()
        {
            if (FindMenuObject("Canvas/MenuContainer/LobbyHostSettings/FilesPanel/File1") != null &&
                FindMenuObject("Canvas/MenuContainer/DeleteFileConfirmation/Panel/Delete") != null) return true;
            if (reported.Add("save-menu"))
                log.LogInfo("This menu has no host save panel; leaving vanilla save controls intact.");
            return false;
        }
    }
}
