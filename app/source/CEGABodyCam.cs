using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycam", "CEGA Body Cam", "1.1.0")]
    [BepInDependency("Zaggy1024.OpenBodyCams", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class BodyCam : BaseUnityPlugin
    {
        private static FieldInfo cameraTransform;
        private static FieldInfo renderersToHide;
        private static FieldInfo monitorRenderer;
        private static FieldInfo monitorMaterialIndex;
        private static FieldInfo monitorDisabledMaterial;
        private static FieldInfo mainBodyCam;
        private static FieldInfo externalCamera;
        private static FieldInfo mapRenderer;
        private static FieldInfo bodyCam;
        private static MethodInfo updateScreen;
        private static PropertyInfo betterMonitors;
        private static PlayerControllerB viewedPlayer;

        private void Awake()
        {
            Type component = AccessTools.TypeByName("OpenBodyCams.BodyCamComponent");
            Type sync = AccessTools.TypeByName("OpenBodyCams.SyncBodyCamToRadarMap");
            Type ship = AccessTools.TypeByName("OpenBodyCams.ShipObjects");
            Type compatibility = AccessTools.TypeByName("OpenBodyCams.Compatibility.GeneralImprovementsCompatibility");
            if (component == null || sync == null || ship == null)
                throw new MissingMemberException("OpenBodyCams 3.0.13 types were not found.");
            MethodInfo frame = AccessTools.Method(component, "SetTargetToPlayer", new[] { typeof(PlayerControllerB) });
            MethodInfo watch = AccessTools.Method(sync, "UpdateBodyCamTarget", Type.EmptyTypes);
            MethodInfo place = AccessTools.Method(ship, "LateInitialization");
            cameraTransform = AccessTools.Field(component, "CameraTransform");
            renderersToHide = AccessTools.Field(component, "currentRenderersToHide");
            monitorRenderer = AccessTools.Field(component, "MonitorRenderer");
            monitorMaterialIndex = AccessTools.Field(component, "MonitorMaterialIndex");
            monitorDisabledMaterial = AccessTools.Field(component, "MonitorDisabledMaterial");
            updateScreen = AccessTools.Method(component, "UpdateScreenMaterial");
            mainBodyCam = AccessTools.Field(ship, "MainBodyCam");
            externalCamera = AccessTools.Field(ship, "ExternalCameraRenderer");
            mapRenderer = AccessTools.Field(sync, "MapRenderer");
            bodyCam = AccessTools.Field(sync, "BodyCam");
            if (frame == null || watch == null || place == null || cameraTransform == null || renderersToHide == null
                || monitorRenderer == null || monitorMaterialIndex == null || monitorDisabledMaterial == null
                || updateScreen == null || mainBodyCam == null || externalCamera == null || mapRenderer == null || bodyCam == null)
                throw new MissingMemberException("OpenBodyCams 3.0.13 body cam API was not found.");
            betterMonitors = compatibility == null ? null : AccessTools.Property(compatibility, "BetterMonitorsEnabled");
            Harmony harmony = new Harmony("cega.company.bodycam");
            harmony.Patch(place, postfix: new HarmonyMethod(typeof(BodyCam), "UseLargeRightMonitor"));
            MethodInfo available = FindGetter("BodyCamsAreAvailable");
            if (available != null) harmony.Patch(available, prefix: new HarmonyMethod(typeof(BodyCam), "BodyCamStaysAvailable"));
            MethodInfo tick = AccessTools.Method(sync, "Update", Type.EmptyTypes);
            if (tick != null) harmony.Patch(tick, postfix: new HarmonyMethod(typeof(BodyCam), "KeepFeedInFacility"));
            harmony.Patch(frame, postfix: new HarmonyMethod(typeof(BodyCam), "ShowPlayerEyes"));
            harmony.Patch(frame, postfix: new HarmonyMethod(typeof(BodyCam), "FrameMimicLikePlayer"));
            Logger.LogInfo("Body cam stays on the large right monitor and shows the selected player's own view, including inside the facility.");
        }

        private static void UseLargeRightMonitor()
        {
            if (betterMonitors != null && (bool)betterMonitors.GetValue(null, null)) return;
            object cam = mainBodyCam.GetValue(null);
            object external = externalCamera.GetValue(null);
            if (cam == null || external == null) return;
            Renderer small = monitorRenderer.GetValue(cam) as Renderer;
            int smallIndex = (int)monitorMaterialIndex.GetValue(cam);
            MeshRenderer large = AccessTools.Field(external.GetType(), "mesh").GetValue(external) as MeshRenderer;
            Camera outside = AccessTools.Field(external.GetType(), "cam").GetValue(external) as Camera;
            if (small == null || large == null || outside == null || outside.targetTexture == null || small == large) return;
            int largeIndex = MaterialIndex(large, outside.targetTexture);
            if (smallIndex < 0 || largeIndex < 0) return;
            Material[] smallMaterials = small.sharedMaterials;
            Material[] largeMaterials = large.sharedMaterials;
            if (smallIndex >= smallMaterials.Length || largeIndex >= largeMaterials.Length) return;
            Material outsideMaterial = largeMaterials[largeIndex];
            smallMaterials[smallIndex] = outsideMaterial;
            small.sharedMaterials = smallMaterials;
            monitorRenderer.SetValue(cam, large);
            monitorMaterialIndex.SetValue(cam, largeIndex);
            monitorDisabledMaterial.SetValue(cam, outsideMaterial);
            updateScreen.Invoke(cam, null);
        }

        private static int MaterialIndex(Renderer renderer, Texture texture)
        {
            Material[] materials = renderer.sharedMaterials;
            for (int index = 0; index < materials.Length; index++)
            {
                Material material = materials[index];
                if (material != null && material.mainTexture == texture) return index;
            }
            return -1;
        }

        private static bool BodyCamStaysAvailable(ref bool __result)
        {
            __result = true;
            return false;
        }

        private static void KeepFeedInFacility(object __instance)
        {
            if (__instance == null || bodyCam == null) return;
            object cam = bodyCam.GetValue(__instance);
            if (cam == null) return;
            PropertyInfo force = cam.GetType().GetProperty("ForceTargetInvalid", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (force != null && force.CanWrite) force.SetValue(cam, false, null);
            AttachToEyes(cam, viewedPlayer);
        }

        private static void ShowPlayerEyes(object __instance, PlayerControllerB player)
        {
            viewedPlayer = player;
            AttachToEyes(__instance, player);
        }

        private static void AttachToEyes(object component, PlayerControllerB player)
        {
            if (component == null || player == null || player.isPlayerDead || player.gameplayCamera == null) return;
            Transform camera = cameraTransform.GetValue(component) as Transform;
            if (camera == null) return;
            Transform eyes = player.gameplayCamera.transform;
            if (camera.parent != eyes) camera.SetParent(eyes, false);
            camera.localPosition = Vector3.zero;
            camera.localRotation = Quaternion.identity;
            Camera lens = camera.GetComponent<Camera>();
            if (lens == null) lens = camera.GetComponentInChildren<Camera>();
            if (lens != null) lens.fieldOfView = player.gameplayCamera.fieldOfView;
        }

        private static MethodInfo FindGetter(string propertyName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException error) { types = error.Types; }
                if (types == null) continue;
                foreach (Type type in types)
                {
                    if (type == null || type.Namespace == null || !type.Namespace.StartsWith("OpenBodyCams", StringComparison.Ordinal)) continue;
                    PropertyInfo property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
                    if (property != null && property.GetGetMethod(true) != null) return property.GetGetMethod(true);
                }
            }
            return null;
        }

        private static void FrameMimicLikePlayer(object __instance, PlayerControllerB player)
        {
            if (player == null || !player.isPlayerDead) return;
            MaskedPlayerEnemy masked = player.redirectToEnemy as MaskedPlayerEnemy;
            if (masked == null) return;
            Transform camera = cameraTransform.GetValue(__instance) as Transform;
            if (camera != null) camera.localPosition = new Vector3(BodyCamFeed.HeadX, BodyCamFeed.HeadY, BodyCamFeed.HeadZ);
            Renderer[] hidden = renderersToHide.GetValue(__instance) as Renderer[];
            if (hidden == null) return;
            HashSet<Renderer> mask = MaskRenderers(masked);
            List<Renderer> face = new List<Renderer>();
            foreach (Renderer renderer in hidden)
            {
                if (renderer == null) continue;
                if (mask.Contains(renderer) || FaceOf(renderer.transform, ((Component)masked).transform)) face.Add(renderer);
            }
            renderersToHide.SetValue(__instance, face.ToArray());
        }

        private static HashSet<Renderer> MaskRenderers(MaskedPlayerEnemy masked)
        {
            HashSet<Renderer> result = new HashSet<Renderer>();
            if (masked.maskTypes != null)
            {
                foreach (GameObject mask in masked.maskTypes)
                {
                    if (mask == null) continue;
                    foreach (Renderer renderer in mask.GetComponentsInChildren<Renderer>(true)) result.Add(renderer);
                }
            }
            if (masked.maskEyesGlow != null)
            {
                foreach (MeshRenderer eye in masked.maskEyesGlow) if (eye != null) result.Add(eye);
            }
            return result;
        }

        private static bool FaceOf(Transform bone, Transform root)
        {
            for (int depth = 0; bone != null && bone != root && depth < 8; depth++)
            {
                if (BodyCamFeed.IsFaceBone(bone.name)) return true;
                bone = bone.parent;
            }
            return false;
        }
    }
}
