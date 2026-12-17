using System;
using System.Reflection;
using BepInEx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycamspectator", "CEGA Spectator BodyCam", "1.4.0")]
    [BepInDependency("Zaggy1024.OpenBodyCams", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class SpectatorBodyCam : BaseUnityPlugin
    {
        private FieldInfo main, camera, monitor;
        private PropertyInfo monitorProperty, blanked;
        private MethodInfo powered;
        private float next;
        private int frames;
        private Camera observed;
        private void Awake()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            Type body = HarmonyLib.AccessTools.TypeByName("OpenBodyCams.BodyCamComponent");
            Type ship = HarmonyLib.AccessTools.TypeByName("OpenBodyCams.ShipObjects");
            if (body == null || ship == null) return;
            main = ship.GetField("MainBodyCam", flags);
            camera = body.GetField("Camera", flags);
            monitor = body.GetField("MonitorRenderer", flags);
            monitorProperty = body.GetProperty("MonitorRenderer", flags);
            blanked = body.GetProperty("IsBlanked", flags);
            powered = body.GetMethod("IsScreenPowered", flags, null, Type.EmptyTypes, null);
            RenderPipelineManager.endCameraRendering += CountFrame;
            Logger.LogInfo("CEGA BodyCam 1.4: stock renderer restored; monitor binding recovery only.");
        }
        private void OnDestroy() { RenderPipelineManager.endCameraRendering -= CountFrame; }
        private void CountFrame(ScriptableRenderContext context, Camera cam)
        {
            if (observed != null && cam == observed) frames++;
        }
        private void LateUpdate()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            try
            {
                if (main == null || camera == null || powered == null || blanked == null) return;
                object receiver = main.GetValue(null);
                if (receiver == null) return;
                var cam = camera.GetValue(receiver) as Camera;
                if (cam != observed) { observed = cam; frames = 0; }
                int rendered = frames;
                frames = 0;
                if (cam == null || cam.targetTexture == null || !cam.targetTexture.IsCreated()) return;
                var renderer = (monitor != null ? monitor.GetValue(receiver) :
                    monitorProperty != null ? monitorProperty.GetValue(receiver, null) : null) as Renderer;
                if (renderer == null) return;
                bool on = (bool)powered.Invoke(receiver, null);
                bool blocked = (bool)blanked.GetValue(receiver, null);
                // Only repair a missing or stale texture on a material already using a render target.
                // Never replace shaders, off/blank materials, camera targets or camera enabled state.
                var materials = renderer.materials;
                int repaired = 0;
                foreach (var material in materials)
                {
                    if (material == null) continue;
                    foreach (string slot in new string[] { "_BaseColorMap", "_EmissiveColorMap", "_MainTex" })
                    {
                        if (!material.HasProperty(slot)) continue;
                        var existing = material.GetTexture(slot);
                        if (on && !blocked && rendered > 0 && existing is RenderTexture && existing != cam.targetTexture)
                        {
                            material.SetTexture(slot, cam.targetTexture);
                            repaired++;
                        }
                        Logger.LogInfo("CEGA monitor slot=" + slot + " texture=" +
                            (existing == null ? "null" : existing.name) + " matches=" + (existing == cam.targetTexture));
                    }
                }
                Logger.LogInfo("CEGA monitor frames=" + rendered + " powered=" + on + " blanked=" + blocked + " repaired=" + repaired);
            }
            catch (Exception ex) { Logger.LogWarning("CEGA monitor diagnostic: " + ex.Message); }
        }
    }
}
