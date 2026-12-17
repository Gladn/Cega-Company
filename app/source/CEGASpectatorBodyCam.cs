using System;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using GameNetcodeStuff;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycamspectator", "CEGA BodyCam", "2.0.0")]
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
        private ConfigEntry<bool> preview;
        private ConfigEntry<string> mode;
        private float nextFrame, nextError;
        private bool signal;
        private PlayerControllerB selected;
        private void Awake()
        {
            monitorPath = Config.Bind("Display", "MonitorObject", "Cube.001", "Exact ship monitor object name");
            monitorSlot = Config.Bind("Display", "MonitorMaterialIndex", 2, "Monitor material slot");
            fps = Config.Bind("Camera", "Framerate", 20, "Frames per second");
            width = Config.Bind("Camera", "Resolution", 320, "Texture width");
            fov = Config.Bind("Camera", "FieldOfView", 65f, "Vertical field of view");
            distance = Config.Bind("Camera", "RenderDistance", 25f, "Far clip distance");
            preview = Config.Bind("Display", "PreviewEnabled", true, "F8 toggles preview");
            mode = Config.Bind("Display", "VisualMode", "NightVision", "Natural or NightVision");
            Logger.LogInfo("CEGA BodyCam 2.0: independent camera; no antenna or OpenBodyCams dependency.");
        }
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8)) preview.Value = !preview.Value;
        }
        private void Release()
        {
            if (feed != null) { feed.enabled = false; Destroy(feed.gameObject); }
            if (texture != null) { texture.Release(); Destroy(texture); }
            feed = null; texture = null; template = null; signal = false;
        }
        private void RestoreMonitor()
        {
            if (screen != null && screenMaterial != null)
            {
                var slots = screen.sharedMaterials;
                int i = monitorSlot.Value;
                if (i >= 0 && i < slots.Length && slots[i] == screenMaterial)
                { slots[i] = originalMaterial; screen.sharedMaterials = slots; }
            }
            if (screenMaterial != null) Destroy(screenMaterial);
            screen = null; screenMaterial = null; originalMaterial = null;
        }
        private void OnDestroy() { RestoreMonitor(); Release(); }
        private void UpdateMonitor()
        {
            if (screen == null)
            {
                var obj = GameObject.Find(monitorPath.Value);
                if (obj == null) return;
                screen = obj.GetComponent<Renderer>();
                if (screen == null) return;
            }
            var slots = screen.sharedMaterials;
            int i = monitorSlot.Value;
            if (i < 0 || i >= slots.Length) return;
            if (screenMaterial == null)
            {
                var shader = Shader.Find("HDRP/Unlit");
                if (shader == null) return;
                originalMaterial = slots[i];
                screenMaterial = new Material(shader);
                screenMaterial.name = "CEGA Independent Monitor";
            }
            screenMaterial.mainTexture = signal ? texture : null;
            screenMaterial.color = !signal ? Color.black : (mode.Value == "NightVision" ? new Color(0.65f,1f,0.65f,1f) : Color.white);
            if (slots[i] != screenMaterial) { slots[i] = screenMaterial; screen.sharedMaterials = slots; }
        }
        private void EnsureCamera(Camera source)
        {
            int w = Mathf.Clamp(width.Value, 160, 1280);
            if (feed != null && template == source && texture != null && texture.width == w) return;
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
            texture.Create();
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
                if (round == null || round.localPlayerController == null) { RestoreMonitor(); Release(); return; }
                var local = round.localPlayerController;
                selected = round.mapScreen == null ? null : round.mapScreen.targetedPlayer;
                if (selected == null) selected = local;
                Camera source = local.gameplayCamera;
                if (source == null) return;
                Transform pose = null;
                if (!selected.isPlayerDead && selected.gameplayCamera != null)
                    pose = selected.gameplayCamera.transform;
                else if (selected.deadBody != null && selected.deadBody.gameObject.activeInHierarchy)
                    pose = selected.deadBody.transform;
                if (pose == null) return;
                EnsureCamera(source);
                feed.transform.SetPositionAndRotation(pose.position, pose.rotation);
                if (selected.isPlayerDead) feed.transform.position += Vector3.up * 0.3f;
                feed.fieldOfView = Mathf.Clamp(fov.Value, 40f, 120f);
                feed.farClipPlane = Mathf.Clamp(distance.Value, 5f, 100f);
                signal = true;
                if (Time.unscaledTime >= nextFrame)
                {
                    nextFrame = Time.unscaledTime + 1f / Mathf.Clamp(fps.Value, 1, 60);
                    feed.enabled = true;
                }
            }
            catch (Exception ex)
            {
                if (Time.unscaledTime >= nextError) { nextError = Time.unscaledTime + 5f; Logger.LogWarning(ex); }
            }
            finally { UpdateMonitor(); }
        }
        private void OnGUI()
        {
            if (!preview.Value) return;
            var rect = new Rect(16, 48, 320, 240);
            if (!signal || texture == null) { GUI.Label(rect, "CEGA BODYCAM - NO SIGNAL"); return; }
            var old = GUI.color;
            try
            {
                if (string.Equals(mode.Value, "NightVision", StringComparison.OrdinalIgnoreCase))
                    GUI.color = new Color(0.65f, 1f, 0.65f, 1f);
                GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, false);
            }
            finally { GUI.color = old; }
            GUI.Label(new Rect(16, 24, 360, 24), "CEGA BodyCam (F8)");
        }
    }
}
