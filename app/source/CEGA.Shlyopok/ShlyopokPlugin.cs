using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Cega.Shlyopok
{
    [BepInPlugin("cega.company.shlyopok", "CEGA Shlyopok", "2.0.0")]
    [BepInDependency("HQ_Team.LethalThingsReloaded.Internals", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class ShlyopokPlugin : BaseUnityPlugin
    {
        private Harmony harmony;
        internal static ManualLogSource Log;
        internal static ShlyopokAssets Assets;
        private static Type dingusType;
        private static bool integrationReady, assetsFailed;
        private static int sequence;

        private void Awake()
        {
            Log = Logger;
            dingusType = AccessTools.TypeByName("LethalThings.MonoBehaviours.Dingus");
            MethodInfo start = dingusType == null ? null : AccessTools.DeclaredMethod(dingusType, "Start");
            if (start == null)
            {
                Log.LogInfo("LethalThingsReloaded Maxwell is unavailable; Shlyopok is inactive.");
                return;
            }
            try
            {
                harmony = new Harmony("cega.company.shlyopok");
                harmony.Patch(start, postfix: new HarmonyMethod(typeof(MaxwellHook), "Started"));
                integrationReady = true;
                Log.LogInfo("Shlyopok Maxwell appearance integration enabled.");
            }
            catch (Exception e)
            {
                if (harmony != null) harmony.UnpatchSelf();
                Log.LogWarning("Shlyopok Maxwell integration disabled: " + e.Message);
            }
        }

        // Select only the original Maxwell mesh under its own animator.
        internal static MeshFilter FindMaxwellMesh(GameObject instance)
        {
            if (!integrationReady || instance == null || dingusType == null || instance.GetComponent(dingusType) == null) return null;
            MeshFilter result = null;
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !String.Equals(filter.sharedMesh.name, "dingus", StringComparison.OrdinalIgnoreCase)
                    || filter.transform.parent == null || filter.transform.parent.GetComponent<Animator>() == null
                    || filter.GetComponent<MeshRenderer>() == null) continue;
                if (result != null) return null;
                result = filter;
            }
            return result;
        }

        // Used by Solo Admin to spawn the existing registered Maxwell prefab.
        public static bool IsMaxwellPrefab(GameObject prefab)
        {
            return FindMaxwellMesh(prefab) != null && EnsureAssets();
        }

        internal static bool EnsureAssets()
        {
            if (Assets != null) return true;
            if (assetsFailed) return false;
            try { Assets = new ShlyopokAssets(); return true; }
            catch (Exception e)
            {
                assetsFailed = true;
                Result("rejected", "maxwell_visual", "assets_unavailable");
                Log.LogWarning("Shlyopok assets could not be loaded: " + e.Message);
                return false;
            }
        }

        internal static void Result(string stage, string action, string reason)
        {
            if (Log != null) Log.LogInfo("CEGA outcome: Shlyopok.Result op=maxwell-" + unchecked(++sequence)
                + " stage=" + stage + " action=" + action + " reasonCode=" + reason);
        }

        private void OnDestroy()
        {
            integrationReady = false;
            if (harmony != null) harmony.UnpatchSelf();
            if (Assets != null) { Assets.Dispose(); Assets = null; }
        }
    }

    internal static class MaxwellHook
    {
        private static bool missingMeshReported;

        internal static void Started(object __instance)
        {
            Component component = __instance as Component;
            if (component == null) return;
            MeshFilter target = ShlyopokPlugin.FindMaxwellMesh(component.gameObject);
            if (target == null)
            {
                if (!missingMeshReported)
                {
                    missingMeshReported = true;
                    ShlyopokPlugin.Result("rejected", "maxwell_visual", "mesh_missing");
                    ShlyopokPlugin.Log.LogWarning("Maxwell's animated mesh was not found; its original appearance was retained.");
                }
                return;
            }
            if (!ShlyopokPlugin.EnsureAssets()) return;
            try
            {
                ShlyopokVisual visual = component.GetComponent<ShlyopokVisual>();
                if (visual == null) visual = component.gameObject.AddComponent<ShlyopokVisual>();
                visual.Apply(target, ShlyopokPlugin.Assets);
                ShlyopokPlugin.Result("applied", "maxwell_visual", "ready");
            }
            catch (Exception e)
            {
                ShlyopokPlugin.Result("rejected", "maxwell_visual", "exception");
                ShlyopokPlugin.Log.LogWarning("Could not replace Maxwell appearance: " + e.Message);
            }
        }
    }
}
