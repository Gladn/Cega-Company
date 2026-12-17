using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using GameNetcodeStuff;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycamspectator", "CEGA BodyCam", "2.0.3")]
    public sealed class SpectatorBodyCam : BaseUnityPlugin
    {
        private Camera feed;
        private Renderer screen;
        private Material screenMaterial, originalMaterial;
        private ConfigEntry<string> monitorPath;
        private ConfigEntry<int> monitorSlot;
        private RenderTexture texture;
        private Camera template;
        private ConfigEntry<int> fps, width;
        private ConfigEntry<float> fov, distance;
        private ConfigEntry<bool> enableCamera, disableOnShip, originalWhenDisabled;
        private ConfigEntry<float> brightness;
        private int ownedSlot = -1;
        
        private ConfigEntry<string> mode;
        private float nextFrame, nextError;
        private bool signal, frameReady;
        private float lastRendered, nextSearch, nextRepair, nextStats;
        private int rendered, stallRebuilds;
        private bool stallNoted, materialApplied, sampledPower = true;
        private float nextPowerSample, nextMaterialCheck;
        private Transform previousPose;
        private PlayerControllerB previousTarget;
        private string previousKind;
        private void OnEnable() { RenderPipelineManager.endCameraRendering += OnRendered; }
        private void OnDisable() { RenderPipelineManager.endCameraRendering -= OnRendered; RestoreMonitor(); Release(); }
        private void OnRendered(ScriptableRenderContext context, Camera camera)
        {
            if (camera != feed || !signal) return;
            frameReady = true; lastRendered = Time.unscaledTime; rendered++;
            stallRebuilds = 0; stallNoted = false;
        }
        private void ReportError(Exception ex)
        {
            if (Time.unscaledTime >= nextError) { nextError = Time.unscaledTime + 5f; Logger.LogWarning(ex); }
        }
        private PlayerControllerB selected;
        private FieldInfo powerField;
        private PropertyInfo powerProperty;
        private bool powerResolved, powerWarning;
        private bool? lastPower;
        private bool IsMonitorPowered(ManualCameraRenderer map)
        {
            if (map == null) return true;
            if (powerResolved && Time.unscaledTime < nextPowerSample) return sampledPower;
            nextPowerSample = Time.unscaledTime + 0.5f;
            if (!powerResolved)
            {
                powerResolved = true;
                powerField = HarmonyLib.AccessTools.Field(typeof(ManualCameraRenderer), "isScreenOn");
                powerProperty = HarmonyLib.AccessTools.Property(typeof(ManualCameraRenderer), "isScreenOn");
            }
            bool powered = true;
            if (powerField != null && powerField.FieldType == typeof(bool)) powered = (bool)powerField.GetValue(map);
            else if (powerProperty != null && powerProperty.PropertyType == typeof(bool)) powered = (bool)powerProperty.GetValue(map, null);
            else if (!powerWarning)
            {
                powerWarning = true;
                Logger.LogWarning("CEGA monitor power state unavailable; keeping feed enabled.");
            }
            if (lastPower != powered) { lastPower = powered; Logger.LogInfo("CEGA monitor power: " + powered); }
            sampledPower = powered;
            return powered;
        }
        private void ForgetRound()
        {
            previousTarget = null; previousPose = null; previousKind = null; selected = null;
            stallRebuilds = 0; stallNoted = false;
        }
        private void Awake()
        {
            monitorPath = Config.Bind("Display", "MonitorObject", "Cube.001", "Exact ship monitor object name");
            monitorSlot = Config.Bind("Display", "MonitorMaterialIndex", 2, "Monitor material slot");
            fps = Config.Bind("Camera", "Framerate", 20, "Frames per second");
            width = Config.Bind("Camera", "Resolution", 320, "Texture width");
            fov = Config.Bind("Camera", "FieldOfView", 65f, "Vertical field of view");
            distance = Config.Bind("Camera", "RenderDistance", 25f, "Far clip distance");
            enableCamera = Config.Bind("Camera", "EnableCamera", true, "Enable independent feed");
            disableOnShip = Config.Bind("Camera", "DisableCameraWhileTargetIsOnShip", false, "Pause ship targets");
            originalWhenDisabled = Config.Bind("Display", "DisplayOriginalScreenWhenDisabled", true, "Restore original screen when disabled");
            brightness = Config.Bind("Display", "Brightness", 1f, "Display tint multiplier");
            mode = Config.Bind("Display", "VisualMode", "NightVision", "Natural or NightVision");
            Logger.LogInfo("CEGA BodyCam 2.0.3: independent camera; no antenna or OpenBodyCams dependency.");
        }
        private void Release()
        {
            if (feed != null) { feed.enabled = false; Destroy(feed.gameObject); }
            if (texture != null) { texture.Release(); Destroy(texture); }
            feed = null; texture = null; template = null; signal = false; frameReady = false; nextFrame = 0;
        }
        private void RestoreMonitor()
        {
            if (screen != null && screenMaterial != null)
            {
                var slots = screen.sharedMaterials;
                int i = ownedSlot;
                if (i >= 0 && i < slots.Length && slots[i] == screenMaterial)
                { slots[i] = originalMaterial; screen.sharedMaterials = slots; }
            }
            if (screenMaterial != null) Destroy(screenMaterial);
            screen = null; screenMaterial = null; originalMaterial = null; ownedSlot = -1; materialApplied = false;
        }
        private void OnDestroy() { RestoreMonitor(); Release(); }
        private Color DisplayTint()
        {
            float b = Mathf.Clamp(brightness.Value, 0f, 1f);
            return mode.Value == "NightVision" ? new Color(b * 0.65f,b,b * 0.65f,1f) : new Color(b,b,b,1f);
        }
        private void UpdateMonitor()
        {
            if (!enableCamera.Value && originalWhenDisabled.Value) { RestoreMonitor(); return; }
            if (ownedSlot >= 0 && ownedSlot != monitorSlot.Value) RestoreMonitor();
            if (screen == null)
            {
                if (Time.unscaledTime < nextSearch) return;
                nextSearch = Time.unscaledTime + 1f;
                if (screenMaterial != null) RestoreMonitor();
                var obj = GameObject.Find(monitorPath.Value);
                if (obj == null) return;
                screen = obj.GetComponent<Renderer>();
                if (screen == null) return;
            }
            var desiredTexture = signal && frameReady ? texture : null;
            var desiredColor = signal && frameReady ? DisplayTint() : Color.black;
            if (screenMaterial != null)
            {
                if (screenMaterial.mainTexture != desiredTexture) screenMaterial.mainTexture = desiredTexture;
                if (screenMaterial.color != desiredColor) screenMaterial.color = desiredColor;
            }
            if (materialApplied && Time.unscaledTime < nextMaterialCheck) return;
            nextMaterialCheck = Time.unscaledTime + 1f;
            var slots = screen.sharedMaterials;
            int i = monitorSlot.Value;
            if (i < 0 || i >= slots.Length) return;
            if (screenMaterial == null)
            {
                var shader = Shader.Find("HDRP/Unlit");
                if (shader == null) return;
                originalMaterial = slots[i];
                ownedSlot = i;
                screenMaterial = new Material(shader);
                screenMaterial.name = "CEGA Independent Monitor";
                if (screenMaterial.mainTexture != desiredTexture) screenMaterial.mainTexture = desiredTexture;
                if (screenMaterial.color != desiredColor) screenMaterial.color = desiredColor;
            }
            if (slots[i] != screenMaterial) { slots[i] = screenMaterial; screen.sharedMaterials = slots; }
            materialApplied = slots[i] == screenMaterial;
        }
        private void EnsureCamera(Camera source)
        {
            int w = Mathf.Clamp(width.Value, 160, 1280);
            if (feed != null && template == source && texture != null && texture.width == w && texture.IsCreated()) return;
            Release();
            var go = new GameObject("CEGA Independent BodyCam");
            go.SetActive(false);
            feed = go.AddComponent<Camera>();
            feed.CopyFrom(source);
            feed.enabled = false;
            var hd = HarmonyLib.AccessTools.TypeByName("UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData");
            if (hd != null) go.AddComponent(hd);
            texture = new RenderTexture(w, w * 3 / 4, 24);
            texture.name = "CEGA Independent Feed";
            if (!texture.Create()) { Release(); throw new InvalidOperationException("CEGA RenderTexture creation failed"); }
            lastRendered = Time.unscaledTime;
            feed.targetTexture = texture;
            feed.stereoTargetEye = StereoTargetEyeMask.None;
            template = source;
            go.SetActive(true);
            Logger.LogInfo("CEGA independent feed created");
        }
        private void LateUpdate()
        {
            if (feed != null) feed.enabled = false;
            signal = false;
            try
            {
                var round = StartOfRound.Instance;
                if (round == null || round.localPlayerController == null) { ForgetRound(); RestoreMonitor(); Release(); return; }
                var local = round.localPlayerController;
                if (!enableCamera.Value || !IsMonitorPowered(round.mapScreen)) { frameReady = false; return; }
                selected = round.mapScreen == null ? local : round.mapScreen.targetedPlayer;
                if (selected == null) return; // radar booster or missing target: no signal, never silently select local
                if (disableOnShip.Value && selected.isInHangarShipRoom) return;
                Camera source = local.gameplayCamera;
                if (source == null) return;
                Transform pose = null;
                string targetKind = "missing";
                bool corpse = false;
                if (!selected.isPlayerDead && selected.gameplayCamera != null)
                { pose = selected.gameplayCamera.transform; targetKind = "player"; }
                else if (selected.isPlayerDead && selected.redirectToEnemy != null && selected.redirectToEnemy.gameObject.activeInHierarchy)
                {
                    pose = selected.redirectToEnemy.eye;
                    if (pose == null) pose = selected.redirectToEnemy.transform;
                    targetKind = "redirected enemy";
                }
                else if (selected.deadBody != null && selected.deadBody.gameObject.activeInHierarchy)
                { pose = selected.deadBody.transform; corpse = true; targetKind = "corpse"; }
                if (previousTarget != selected || previousKind != targetKind || previousPose != pose)
                {
                    previousTarget = selected; previousKind = targetKind; previousPose = pose;
                    frameReady = false; lastRendered = Time.unscaledTime;
                    Logger.LogInfo("CEGA radar target: slot " + selected.playerClientId + " (" + targetKind + ")");
                }
                if (pose == null) { frameReady = false; return; }
                if (feed != null && Time.unscaledTime - lastRendered > 3f && Time.unscaledTime >= nextRepair)
                {
                    if (SpectatorFeedWatchdog.ShouldRebuild(stallRebuilds))
                    {
                        stallRebuilds++;
                        nextRepair = Time.unscaledTime + 10f;
                        Logger.LogWarning("CEGA render watchdog: rebuilding stalled feed");
                        Release();
                    }
                    else if (!stallNoted)
                    {
                        stallNoted = true;
                        Logger.LogWarning("CEGA render watchdog: feed stayed stalled; not rebuilding again");
                    }
                }
                EnsureCamera(source);
                feed.transform.SetPositionAndRotation(pose.position, pose.rotation);
                if (corpse) feed.transform.position += Vector3.up * 0.3f;
                else if (targetKind == "redirected enemy") feed.transform.position += pose.forward * 0.15f;
                feed.fieldOfView = Mathf.Clamp(fov.Value, 40f, 120f);
                feed.farClipPlane = Mathf.Clamp(distance.Value, 5f, 100f);
                signal = true;
                if (Time.unscaledTime >= nextStats)
                {
                    Logger.LogInfo("CEGA render health: completed frames=" + rendered + ", ready=" + frameReady);
                    rendered = 0; nextStats = Time.unscaledTime + 15f;
                }
                if (Time.unscaledTime >= nextFrame)
                {
                    nextFrame = Time.unscaledTime + 1f / Mathf.Clamp(fps.Value, 1, 60);
                    feed.enabled = true;
                }
            }
            catch (Exception ex)
            {
                signal = false; frameReady = false; ReportError(ex);
            }
            finally
            {
                try { if (StartOfRound.Instance != null && StartOfRound.Instance.localPlayerController != null) UpdateMonitor(); }
                catch (Exception ex) { ReportError(ex); }
            }
        }
    }
}
