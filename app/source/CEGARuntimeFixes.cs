using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using LethalLevelLoader;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.runtimefixes", "CEGA Runtime Fixes", "1.2.1")]
    [BepInDependency("LCBetterSaves", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("rectorado.JKConfig", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("imabatby.lethallevelloader", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("Emil.UsualScrap", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("com.malco.lethalcompany.moreshipupgrades", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("FlipMods.TooManyEmotes", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("HQ_Team.LethalThingsReloaded.Internals", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("egeadam.MoreScreams", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class RuntimeFixes : BaseUnityPlugin
    {
        private Harmony harmony;
        private static ManualLogSource log;
        private static readonly HashSet<string> reported = new HashSet<string>();

        private void Awake()
        {
            log = Logger;
            harmony = new Harmony("cega.company.runtimefixes");
            Type saves = AccessTools.TypeByName("LCBetterSaves.Plugin");
            MethodInfo init = AccessTools.Method(saves, "InitializeBetterSaves");
            Type itemConfig = AccessTools.TypeByName("JKConfig.ContentCfg.ItemContentConfig");
            MethodInfo load = AccessTools.Method(itemConfig, "LoadCfg");
            MethodInfo registration = AccessTools.Method(typeof(NetworkPrefabs), "AddPrefabRegistration");
            if (init == null || load == null || registration == null)
                throw new MissingMethodException("CEGA runtime-fix targets do not match the pinned packages.");
            try
            {
                foreach (Type type in saves.Assembly.GetTypes())
                    foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
                        if (!method.IsAbstract && !method.ContainsGenericParameters && method.GetMethodBody() != null)
                            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(RuntimeFixes), "FindInactiveMenuObjects"));
                harmony.Patch(init, prefix: new HarmonyMethod(typeof(RuntimeFixes), "SaveMenuReady"));
                harmony.Patch(load, prefix: new HarmonyMethod(typeof(RuntimeFixes), "EnsureMatchingProperties"));
                harmony.Patch(registration, prefix: new HarmonyMethod(typeof(RuntimeFixes), "SkipIdenticalPrefab"));
                GameplayFixes.Install(harmony, log, this);
            }
            catch { harmony.UnpatchSelf(); throw; }
            log.LogInfo("Save menu inactive-object lookup, missing item matching data and identical prefab registration guards ready.");
        }

        private static IEnumerable<CodeInstruction> FindInactiveMenuObjects(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.Method(typeof(GameObject), "Find", new Type[] { typeof(string) });
            MethodInfo replacement = AccessTools.Method(typeof(RuntimeFixes), "FindMenuObject");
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

        private static void EnsureMatchingProperties(object __instance)
        {
            FieldInfo field = AccessTools.Field(__instance.GetType(), "Content");
            ExtendedItem content = field == null ? null : field.GetValue(__instance) as ExtendedItem;
            if (content == null || content.LevelMatchingProperties != null) return;
            content.LevelMatchingProperties = LevelMatchingProperties.Create(content);
            log.LogInfo("Created missing level matching data for item: " + content.name);
        }

        private static bool SkipIdenticalPrefab(NetworkPrefabs __instance, NetworkPrefab __0, ref bool __result)
        {
            if (__0 == null || __0.Prefab == null || __0.Override != NetworkPrefabOverride.None) return true;
            NetworkPrefab existing;
            uint hash;
            try { hash = __0.SourcePrefabGlobalObjectIdHash; }
            catch (InvalidOperationException) { return true; } // let Validate report malformed entries
            if (hash == 0) return true;
            if (!__instance.NetworkPrefabOverrideLinks.TryGetValue(hash, out existing)) return true;
            if (existing.Override == NetworkPrefabOverride.None && existing.Prefab == __0.Prefab)
            {
                // The original rejects this duplicate too. Avoid the redundant
                // registration, without modifying hashes or admitting conflicts.
                __result = false;
                if (reported.Add("duplicate:" + hash)) log.LogInfo("Skipped repeated registration of the same prefab: " + __0.Prefab.name + " (" + hash + ")");
                return false;
            }
            if (reported.Add("collision:" + hash))
                log.LogError("Different prefabs share network hash " + hash + ": " +
                    (existing.Prefab == null ? "<null>" : existing.Prefab.name) + " / " + __0.Prefab.name +
                    ". Original rejection retained; all peers must use identical content.");
            return true;
        }

        private void OnDestroy() { GameplayFixes.Shutdown(); if (harmony != null) harmony.UnpatchSelf(); }
    }
}
