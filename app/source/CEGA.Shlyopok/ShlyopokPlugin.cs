using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Cega.Shlyopok
{
    [BepInPlugin("cega.company.shlyopok", "CEGA Shlyopok", "1.0.0")]
    [BepInDependency("Jordo.NeedyCats", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class ShlyopokPlugin : BaseUnityPlugin
    {
        private Harmony harmony;
        internal static ManualLogSource Log;
        internal static ConfigEntry<float> Chance;
        internal static ShlyopokAssets Assets;
        internal static FieldInfo Names, Skin;
        internal static Type CatType;
        internal static bool SelectionPatched, AssetsFailed;
        internal const string CatName = "Шлёпок";

        private void Awake()
        {
            Log = Logger;
            Chance = Config.Bind("Shlyopok", "Chance percent", 25f,
                new ConfigDescription("Chance that a newly spawned NeedyCats cat is Shlyopok. Set on the host.",
                    new AcceptableValueRange<float>(0f, 100f)));
            Type cat = AccessTools.TypeByName("NeedyCats.NeedyCatProp");
            if (cat == null) { Log.LogInfo("NeedyCats is absent; Shlyopok is inactive."); return; }
            CatType = cat;
            Names = AccessTools.Field(cat, "CatNames");
            Skin = AccessTools.Field(cat, "skinnedMeshRenderer");
            MethodInfo awake = AccessTools.Method(cat, "Awake");
            MethodInfo start = AccessTools.Method(cat, "Start");
            MethodInfo nameRpc = AccessTools.Method(cat, "SetCatNameClientRpc", new Type[] { typeof(string) });
            Type grabbable = AccessTools.TypeByName("GrabbableObject");
            MethodInfo enableMeshes = grabbable == null ? null : AccessTools.Method(grabbable, "EnableItemMeshes", new Type[] { typeof(bool) });
            if (Names == null || Skin == null || awake == null || start == null || nameRpc == null || enableMeshes == null)
            {
                Log.LogWarning("Unsupported NeedyCats version; Shlyopok is inactive.");
                return;
            }
            try
            {
                harmony = new Harmony("cega.company.shlyopok");
                harmony.Patch(start, transpiler: new HarmonyMethod(typeof(CatHooks), "SelectName"));
                if (!SelectionPatched) throw new InvalidOperationException("NeedyCats name selection was not recognized");
                HarmonyMethod append = new HarmonyMethod(typeof(CatHooks), "AppendName");
                append.priority = Priority.Last;
                harmony.Patch(awake, postfix: append);
                harmony.Patch(nameRpc, postfix: new HarmonyMethod(typeof(CatHooks), "NameReceived"));
                harmony.Patch(enableMeshes, postfix: new HarmonyMethod(typeof(CatHooks), "ItemMeshesEnabled"));
                Log.LogInfo("Shlyopok integration enabled.");
            }
            catch (Exception e)
            {
                if (harmony != null) harmony.UnpatchSelf();
                Log.LogWarning("Shlyopok integration disabled: " + e.Message);
            }
        }

        internal static bool EnsureAssets()
        {
            if (Assets != null) return true;
            if (AssetsFailed) return false;
            try { Assets = new ShlyopokAssets(); return true; }
            catch (Exception e)
            {
                AssetsFailed = true;
                Log.LogWarning("Shlyopok assets could not be loaded: " + e.Message);
                return false;
            }
        }

        private void OnDestroy()
        {
            if (harmony != null) harmony.UnpatchSelf();
            if (Assets != null) { Assets.Dispose(); Assets = null; }
        }
    }

    internal static class CatHooks
    {
        // Replace only the Range call immediately following the CatNames array length.
        internal static IEnumerable<CodeInstruction> SelectName(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            MethodInfo choose = AccessTools.Method(typeof(CatHooks), "ChooseNameIndex");
            int matches = 0, location = -1;
            for (int i = 3; i < code.Count; i++)
            {
                MethodInfo call = code[i].operand as MethodInfo;
                FieldInfo field = code[i - 3].operand as FieldInfo;
                if (code[i].opcode == OpCodes.Call && call != null && call.DeclaringType == typeof(UnityEngine.Random)
                    && call.Name == "Range" && call.GetParameters().Length == 2
                    && call.GetParameters()[0].ParameterType == typeof(int)
                    && code[i - 1].opcode == OpCodes.Conv_I4 && code[i - 2].opcode == OpCodes.Ldlen
                    && code[i - 3].opcode == OpCodes.Ldfld && field == ShlyopokPlugin.Names)
                { matches++; location = i; }
            }
            ShlyopokPlugin.SelectionPatched = matches == 1;
            if (matches == 1) code[location].operand = choose;
            return code;
        }

        public static int ChooseNameIndex(int minimum, int maximum)
        {
            // The appended entry is last. Existing name indices stay unchanged.
            if (maximum <= 1) return minimum;
            if (!ShlyopokPlugin.AssetsFailed && UnityEngine.Random.value * 100f < ShlyopokPlugin.Chance.Value) return maximum - 1;
            return UnityEngine.Random.Range(minimum, maximum - 1);
        }

        internal static void AppendName(object __instance)
        {
            try
            {
                Array names = ShlyopokPlugin.Names.GetValue(__instance) as Array;
                if (names == null || names.Length == 0) return;
                Type element = names.GetType().GetElementType();
                object last = names.GetValue(names.Length - 1);
                FieldInfo item1 = element.GetField("Item1");
                if (item1 == null || (string)item1.GetValue(last) == ShlyopokPlugin.CatName) return;
                Array extended = Array.CreateInstance(element, names.Length + 1);
                Array.Copy(names, extended, names.Length);
                extended.SetValue(Activator.CreateInstance(element, new object[] { ShlyopokPlugin.CatName, -1 }), names.Length);
                ShlyopokPlugin.Names.SetValue(__instance, extended);
            }
            catch (Exception e) { ShlyopokPlugin.Log.LogWarning("Could not register Shlyopok: " + e.Message); }
        }

        internal static void NameReceived(object __instance, string __0)
        {
            Component cat = __instance as Component;
            if (cat == null) return;
            ShlyopokVisual visual = cat.GetComponent<ShlyopokVisual>();
            if (__0 != ShlyopokPlugin.CatName)
            {
                if (visual != null) visual.Clear();
                return;
            }
            try
            {
                if (!ShlyopokPlugin.EnsureAssets()) return;
                SkinnedMeshRenderer source = ShlyopokPlugin.Skin.GetValue(__instance) as SkinnedMeshRenderer;
                if (source == null) source = cat.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (source == null) throw new InvalidOperationException("NeedyCats renderer is missing");
                if (visual == null) visual = cat.gameObject.AddComponent<ShlyopokVisual>();
                visual.Show(source, ShlyopokPlugin.Assets);
            }
            catch (Exception e)
            {
                if (visual != null) visual.Clear();
                ShlyopokPlugin.Log.LogWarning("Could not show Shlyopok: " + e.Message);
            }
        }

        internal static void ItemMeshesEnabled(object __instance, bool __0)
        {
            if (ShlyopokPlugin.CatType == null || !ShlyopokPlugin.CatType.IsInstanceOfType(__instance)) return;
            Component cat = __instance as Component;
            if (cat == null) return;
            ShlyopokVisual visual = cat.GetComponent<ShlyopokVisual>();
            if (visual != null) visual.SetItemMeshesEnabled(__0);
        }
    }
}
