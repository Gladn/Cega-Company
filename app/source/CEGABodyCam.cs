using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycam", "CEGA Body Cam", "1.1.3")]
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
        private static ManualLogSource telemetry;
        private static readonly ConditionalWeakTable<object, FeedTarget> feeds = new ConditionalWeakTable<object, FeedTarget>();

        private sealed class FeedTarget
        {
            internal PlayerControllerB Player;
            internal Transform Eyes;
            internal Transform Camera;
            internal Camera Lens;
            internal PropertyInfo ForceInvalid;
            internal bool ForceResolved;
            internal int LastKind = -1;
            internal ulong LastSlot;
            internal bool LastInside, LastPose;
        }

        private void Awake()
        {
            telemetry = Logger;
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
            Type antenna = AccessTools.TypeByName("OpenBodyCams.EnableMainBodyCam");
            MethodInfo stored = antenna == null ? null : AccessTools.Method(antenna, "OnDisable");
            if (stored != null) harmony.Patch(stored, prefix: new HarmonyMethod(typeof(BodyCam), "StoredAntennaKeepsTheView"));
            MethodInfo available = FindGetter("BodyCamsAreAvailable");
            if (available != null) harmony.Patch(available, prefix: new HarmonyMethod(typeof(BodyCam), "BodyCamStaysAvailable"));
            ForgetAntennaUpgrade();
            MethodInfo tick = AccessTools.Method(sync, "Update", Type.EmptyTypes);
            if (tick != null) harmony.Patch(tick, postfix: new HarmonyMethod(typeof(BodyCam), "KeepFeedInFacility"));
            harmony.Patch(frame, postfix: new HarmonyMethod(typeof(BodyCam), "ShowPlayerEyes"));
            harmony.Patch(frame, postfix: new HarmonyMethod(typeof(BodyCam), "FrameMimicLikePlayer"));
            Logger.LogInfo("Body cam stays on the large right monitor and shows the selected player's own view, including inside the facility.");
        }

        private static void UseLargeRightMonitor()
        {
            PlaceFeedOnLargeRight();
            TurnReceiverOn();
        }

        private static bool StoredAntennaKeepsTheView()
        {
            TurnReceiverOn();
            return false;
        }

        private static void ForgetAntennaUpgrade()
        {
            try
            {
                BaseUnityPlugin owner = null;
                foreach (var pair in BepInEx.Bootstrap.Chainloader.PluginInfos)
                {
                    if (pair.Key == "Zaggy1024.OpenBodyCams") owner = pair.Value.Instance;
                }
                if (owner == null || owner.Config == null) return;
                foreach (System.Collections.Generic.KeyValuePair<BepInEx.Configuration.ConfigDefinition, BepInEx.Configuration.ConfigEntryBase> item in owner.Config)
                {
                    BepInEx.Configuration.ConfigEntryBase entry = item.Value;
                    if (entry == null || entry.Definition.Section != "ShipUpgrade" || entry.Definition.Key != "Enabled") continue;
                    PropertyInfo value = entry.GetType().GetProperty("Value");
                    if (value == null || value.PropertyType != typeof(bool) || !(bool)value.GetValue(entry, null)) return;
                    value.SetValue(entry, false, null);
                    telemetry.LogInfo("CEGA telemetry: bodycam antenna upgrade cleared");
                    return;
                }
            }
            catch (Exception error)
            {
                telemetry.LogWarning("Body cam could not clear the antenna upgrade: " + error.Message);
            }
        }

        private static void TurnReceiverOn()
        {
            Type upgrades = AccessTools.TypeByName("OpenBodyCams.ShipUpgrades");
            FieldInfo placed = upgrades == null ? null : AccessTools.Field(upgrades, "BodyCamUnlockableIsPlaced");
            if (placed != null) placed.SetValue(null, true);
            object cam = mainBodyCam == null ? null : mainBodyCam.GetValue(null);
            Behaviour receiver = cam as Behaviour;
            if (receiver == null)
            {
                if (telemetry != null) telemetry.LogWarning("Body cam receiver was not created.");
                return;
            }
            if (!receiver.enabled) receiver.enabled = true;
            if (updateScreen != null) updateScreen.Invoke(cam, null);
            if (telemetry != null) telemetry.LogInfo("CEGA telemetry: bodycam receiver=on");
        }

        private static void PlaceFeedOnLargeRight()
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
            telemetry.LogInfo("CEGA telemetry: bodycam monitor=large-right");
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
            FeedTarget feed = FeedFor(cam);
            if (!ShouldClearInvalid(feed.Player))
            {
                ReportFeed(feed);
                return;
            }
            if (!feed.ForceResolved)
            {
                feed.ForceInvalid = cam.GetType().GetProperty("ForceTargetInvalid", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                feed.ForceResolved = true;
            }
            if (feed.ForceInvalid != null && feed.ForceInvalid.CanWrite) feed.ForceInvalid.SetValue(cam, false, null);
            AttachToEyes(cam, feed);
            ReportFeed(feed);
        }

        private static void ShowPlayerEyes(object __instance, PlayerControllerB player)
        {
            if (__instance == null) return;
            FeedTarget feed = FeedFor(__instance);
            if (!ReferenceEquals(feed.Player, player))
            {
                feed.Eyes = null;
                feed.Camera = null;
                feed.Lens = null;
            }
            feed.Player = player;
            AttachToEyes(__instance, feed);
            ReportFeed(feed);
        }

        private static void ReportFeed(FeedTarget feed)
        {
            PlayerControllerB player = feed.Player;
            int kind = player == null ? 0 : !player.isPlayerDead ? 1 : player.redirectToEnemy is MaskedPlayerEnemy ? 2 : 3;
            ulong slot = player == null ? 0 : player.playerClientId;
            bool inside = player != null && player.isInsideFactory;
            bool pose = feed.Camera != null && feed.Eyes != null && feed.Camera.parent == feed.Eyes;
            if (kind == feed.LastKind && slot == feed.LastSlot && inside == feed.LastInside && pose == feed.LastPose) return;
            feed.LastKind = kind;
            feed.LastSlot = slot;
            feed.LastInside = inside;
            feed.LastPose = pose;
            string target = kind == 0 ? "none" : kind == 1 ? "player" : kind == 2 ? "mimic" : "dead";
            telemetry.LogInfo("CEGA telemetry: bodycam target=" + target + " slot=" + slot + " inside=" + inside + " eyes=" + pose);
        }

        private static FeedTarget FeedFor(object component)
        {
            FeedTarget feed;
            if (!feeds.TryGetValue(component, out feed))
            {
                feed = new FeedTarget();
                feeds.Add(component, feed);
            }
            return feed;
        }

        private static bool ShouldClearInvalid(PlayerControllerB player)
        {
            if (player == null || player.gameplayCamera == null) return false;
            if (!player.isPlayerDead) return true;
            return player.redirectToEnemy != null;
        }

        private static void AttachToEyes(object component, FeedTarget feed)
        {
            PlayerControllerB player = feed == null ? null : feed.Player;
            if (component == null || player == null || player.isPlayerDead || player.gameplayCamera == null) return;
            if (feed.Camera == null) feed.Camera = cameraTransform.GetValue(component) as Transform;
            Transform camera = feed.Camera;
            if (camera == null) return;
            Transform eyes = player.gameplayCamera.transform;
            if (!ReferenceEquals(feed.Eyes, eyes))
            {
                feed.Eyes = eyes;
                feed.Lens = null;
            }
            if (camera.parent != eyes) camera.SetParent(eyes, false);
            camera.localPosition = Vector3.zero;
            camera.localRotation = Quaternion.identity;
            if (feed.Lens == null)
            {
                feed.Lens = camera.GetComponent<Camera>();
                if (feed.Lens == null) feed.Lens = camera.GetComponentInChildren<Camera>();
            }
            if (feed.Lens != null) feed.Lens.fieldOfView = player.gameplayCamera.fieldOfView;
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
