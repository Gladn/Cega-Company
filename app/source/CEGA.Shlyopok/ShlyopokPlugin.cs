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
    [BepInPlugin("cega.company.shlyopok", "CEGA Shlyopok", "1.1.0")]
    [BepInDependency("Jordo.NeedyCats", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class ShlyopokPlugin : BaseUnityPlugin
    {
        private Harmony harmony;
        internal static ManualLogSource Log;
        internal static ConfigEntry<float> Chance;
        internal static ConfigEntry<float> MusicVolume;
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
            MusicVolume = Config.Bind("Shlyopok", "Music volume", .12f,
                new ConfigDescription("Local volume of Shlyopok's original instrumental music. Zero mutes it.",
                    new AcceptableValueRange<float>(0f, 1f)));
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
                return;
            }
            try
            {
                MethodInfo lateUpdate = AccessTools.DeclaredMethod(typeof(GrabbableObject), "LateUpdate");
                if (lateUpdate == null) throw new MissingMethodException("GrabbableObject.LateUpdate");
                HarmonyMethod heldPose = new HarmonyMethod(typeof(CatHooks), "AlignHeldShlyopok");
                heldPose.priority = Priority.Last;
                harmony.Patch(lateUpdate, postfix: heldPose);
            }
            catch (Exception e)
            {
                Log.LogWarning("Shlyopok held orientation unavailable: " + e.Message);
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

        // Called before the host spawns a NeedyCats prefab from Solo Admin.
        public static bool MarkForSpawn(GameObject instance)
        {
            if (instance == null || !SelectionPatched || CatType == null ||
                instance.GetComponent(CatType) == null || !EnsureAssets()) return false;
            if (instance.GetComponent<ShlyopokSpawnMarker>() == null)
                instance.AddComponent<ShlyopokSpawnMarker>();
            return true;
        }

        private void OnDestroy()
        {
            if (harmony != null) harmony.UnpatchSelf();
            if (Assets != null) { Assets.Dispose(); Assets = null; }
            ShlyopokMusic.DisposeClip();
        }
    }

    public sealed class ShlyopokSpawnMarker : MonoBehaviour { }

    internal static class ShlyopokTrace
    {
        private static int sequence;
        internal static string Begin() { return "cat-" + unchecked(++sequence); }
        internal static void Result(string op, string stage, string action, string reason)
        {
            if (ShlyopokPlugin.Log != null)
                ShlyopokPlugin.Log.LogInfo("CEGA outcome: Shlyopok.Result op=" + op + " stage=" + stage
                    + " action=" + action + " reasonCode=" + reason);
        }
    }

    internal static class CatHooks
    {
        // The game resets the held object's rotation to the hand pose each LateUpdate.
        // Apply the V6 model's forward correction after that reset on every peer.
        internal static void AlignHeldShlyopok(GrabbableObject __instance)
        {
            if (__instance == null || !__instance.isHeld || __instance.isPocketed ||
                __instance.isHeldByEnemy || __instance.parentObject == null) return;
            ShlyopokVisual visual = __instance.GetComponent<ShlyopokVisual>();
            if (visual == null || !visual.IsShowing) return;
            __instance.transform.Rotate(0f, 180f, 0f, Space.Self);
            visual.HeldPoseApplied();
        }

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
            if (matches == 1)
            {
                // Supply the cat instance so an explicitly spawned cat can select its own name.
                CodeInstruction call = code[location];
                CodeInstruction instance = new CodeInstruction(OpCodes.Ldarg_0);
                instance.labels.AddRange(call.labels);
                call.labels.Clear();
                instance.blocks.AddRange(call.blocks);
                call.blocks.Clear();
                call.operand = choose;
                code.Insert(location, instance);
            }
            return code;
        }

        public static int ChooseNameIndex(int minimum, int maximum, object instance)
        {
            // The appended entry is last. Existing name indices stay unchanged.
            if (maximum <= 1) return minimum;
            Component cat = instance as Component;
            if (cat != null)
            {
                ShlyopokSpawnMarker marker = cat.GetComponent<ShlyopokSpawnMarker>();
                if (marker != null)
                {
                    UnityEngine.Object.Destroy(marker);
                    ShlyopokTrace.Result(ShlyopokTrace.Begin(), "selected", "spawn", "admin");
                    return maximum - 1;
                }
            }
            if (!ShlyopokPlugin.AssetsFailed && UnityEngine.Random.value * 100f < ShlyopokPlugin.Chance.Value)
            {
                ShlyopokTrace.Result(ShlyopokTrace.Begin(), "selected", "spawn", "chance");
                return maximum - 1;
            }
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
            string op = ShlyopokTrace.Begin();
            try
            {
                ShlyopokTrace.Result(op, "received", "name", "shlyopok");
                if (!ShlyopokPlugin.EnsureAssets())
                {
                    ShlyopokTrace.Result(op, "rejected", "visual", "assets");
                    return;
                }
                SkinnedMeshRenderer source = ShlyopokPlugin.Skin.GetValue(__instance) as SkinnedMeshRenderer;
                if (source == null) source = cat.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (source == null) throw new InvalidOperationException("NeedyCats renderer is missing");
                if (visual == null) visual = cat.gameObject.AddComponent<ShlyopokVisual>();
                visual.Show(source, ShlyopokPlugin.Assets, op);
            }
            catch (Exception e)
            {
                if (visual != null) visual.Clear();
                ShlyopokTrace.Result(op, "rejected", "visual", "exception");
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
