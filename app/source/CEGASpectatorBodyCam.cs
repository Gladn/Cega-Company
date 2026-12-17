using System;
using System.Reflection;
using BepInEx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycamspectator", "CEGA Spectator BodyCam", "1.7.0")]
    [BepInDependency("Zaggy1024.OpenBodyCams", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class SpectatorBodyCam : BaseUnityPlugin
    {
        private FieldInfo main, camera, monitor, onMaterial, monitorIndex;
        private bool preview = true;
        private string lastBinding;
        private BepInEx.Configuration.ConfigEntry<bool> repairBinding;
        private PropertyInfo monitorProperty, blanked;
        private MethodInfo powered;
        private float next;
        private static PropertyInfo force, invalid, target, status;
        private static FieldInfo player;
        private static MethodInfo screen;
        private static FieldInfo mainReceiver;
        private static SpectatorBodyCam instance;
        private HarmonyLib.Harmony harmony;
        private static string lastState;
        private static float nextError;
        private int frames;
        private Camera observed;
        private float nextSample;
        private bool pending;
        private bool disposed;
        private static readonly string[] Slots = { "_BaseColorMap", "_EmissiveColorMap", "_MainTex" };
        private void Awake()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            Type body = HarmonyLib.AccessTools.TypeByName("OpenBodyCams.BodyCamComponent");
            Type ship = HarmonyLib.AccessTools.TypeByName("OpenBodyCams.ShipObjects");
            if (body == null || ship == null) return;
            repairBinding = Config.Bind("Recovery", "RepairMainTexture", true, "Restore only the original active BodyCam material texture.");
            onMaterial = body.GetField("MonitorOnMaterial", flags);
            monitorIndex = body.GetField("MonitorMaterialIndex", flags);
            main = ship.GetField("MainBodyCam", flags);
            camera = body.GetField("Camera", flags);
            monitor = body.GetField("MonitorRenderer", flags);
            monitorProperty = body.GetProperty("MonitorRenderer", flags);
            blanked = body.GetProperty("IsBlanked", flags);
            powered = body.GetMethod("IsScreenPowered", flags, null, Type.EmptyTypes, null);
            force = body.GetProperty("ForceEnableCamera", flags);
            invalid = body.GetProperty("ForceTargetInvalid", flags);
            target = body.GetProperty("CurrentTarget", flags);
            status = body.GetProperty("CameraStatus", flags);
            player = body.GetField("currentPlayer", flags);
            screen = powered;
            mainReceiver = main;
            instance = this;
            var late = body.GetMethod("LateUpdate", flags);
            if (late != null && force != null && force.CanWrite && mainReceiver != null && screen != null)
            {
                harmony = new HarmonyLib.Harmony("cega.company.bodycamspectator.render");
                harmony.Patch(late, prefix: new HarmonyLib.HarmonyMethod(typeof(SpectatorBodyCam), "BeforeRender"),
                    finalizer: new HarmonyLib.HarmonyMethod(typeof(SpectatorBodyCam), "AfterRender"));
            }
            else Logger.LogWarning("CEGA render hook unavailable; stock behavior retained");
            RenderPipelineManager.endCameraRendering += CountFrame;
            Logger.LogInfo("CEGA BodyCam 1.7: original mainTexture binding and independent preview.");
        }
        private void OnDestroy() {
            disposed = true;
            RenderPipelineManager.endCameraRendering -= CountFrame;
            if (harmony != null) harmony.UnpatchSelf();
            instance = null;
        }
        private static void BeforeRender(object __instance, out bool? __state)
        {
            __state = null;
            try
            {
                if (!ReferenceEquals(mainReceiver.GetValue(null), __instance)) return;
                var round = StartOfRound.Instance;
                if (round == null || round.localPlayerController == null ||
                    !round.localPlayerController.isPlayerDead || !(bool)screen.Invoke(__instance, null)) return;
                // Keep stock target selection, validity checks and frame limiter.
                __state = (bool)force.GetValue(__instance, null);
                force.SetValue(__instance, true, null);
            }
            catch (Exception ex) { ReportError(ex); }
        }
        private static Exception AfterRender(object __instance, bool? __state, Exception __exception)
        {
            try
            {
                if (__state.HasValue) force.SetValue(__instance, __state.Value, null);
                if (instance == null || !ReferenceEquals(mainReceiver.GetValue(null), __instance)) return __exception;
                var round = StartOfRound.Instance;
                var local = round == null ? null : round.localPlayerController;
                var selected = player == null ? null : player.GetValue(__instance) as GameNetcodeStuff.PlayerControllerB;
                var t = target == null ? null : target.GetValue(__instance, null) as Transform;
                string state = "observerDead=" + (local != null && local.isPlayerDead) +
                    " targetDead=" + (selected != null && selected.isPlayerDead) +
                    " target=" + (t == null ? "null" : t.name) +
                    " status=" + (status == null ? "unknown" : status.GetValue(__instance, null)) +
                    " invalid=" + (invalid == null ? "unknown" : invalid.GetValue(__instance, null)) +
                    " ghostOverride=" + __state.HasValue;
                if (state != lastState) { lastState = state; instance.Logger.LogInfo("CEGA render transition " + state); }
            }
            catch (Exception ex) { ReportError(ex); }
            return __exception;
        }
        private static void ReportError(Exception ex)
        {
            if (instance == null || Time.unscaledTime < nextError) return;
            nextError = Time.unscaledTime + 5f;
            instance.Logger.LogWarning("CEGA render hook: " + ex);
        }
        private void CountFrame(ScriptableRenderContext context, Camera cam)
        {
            if (observed != null && cam == observed) frames++;
        }
        private void Sample(Camera cam, object receiver)
        {
            var round = StartOfRound.Instance;
            var local = round == null ? null : round.localPlayerController;
            bool dead = local != null && local.isPlayerDead;
            var t = target == null ? null : target.GetValue(receiver, null) as Transform;
            string label = "dead=" + dead + " target=" + (t == null ? "null" : t.name);
            Logger.LogInfo("CEGA pose " + label + " position=" + cam.transform.position +
                " rotation=" + cam.transform.rotation + " mask=" + cam.cullingMask +
                " near=" + cam.nearClipPlane + " far=" + cam.farClipPlane +
                " targetPosition=" + (t == null ? "null" : t.position.ToString()));
            var hdType = HarmonyLib.AccessTools.TypeByName("UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData");
            if (hdType != null)
            {
                var hd = cam.GetComponent(hdType);
                if (hd != null)
                    foreach (string key in new string[] { "volumeLayerMask", "clearColorMode", "customRenderingSettings", "backgroundColorHDR" })
                    {
                        var p = hdType.GetProperty(key);
                        if (p != null) Logger.LogInfo("CEGA HDRP " + label + " " + key + "=" + p.GetValue(hd, null));
                    }
            }
            if (pending || !SystemInfo.supportsAsyncGPUReadback) return;
            pending = true;
            try
            {
                AsyncGPUReadback.Request(cam.targetTexture, 0, TextureFormat.RGBA32, request =>
                {
                    pending = false;
                    if (disposed) return;
                    if (request.hasError) { Logger.LogWarning("CEGA pixels readback failed " + label); return; }
                    try
                    {
                        var data = request.GetData<Color32>();
                        int count = 0, dark = 0, peak = 0;
                        int step = Math.Max(1, data.Length / 4096);
                        for (int i = 0; i < data.Length; i += step)
                        {
                            var pixel = data[i];
                            int value = Math.Max(pixel.r, Math.Max(pixel.g, pixel.b));
                            if (value <= 4) dark++;
                            if (value > peak) peak = value;
                            count++;
                        }
                        Logger.LogInfo("CEGA pixels " + label + " samples=" + count +
                            " dark=" + dark + " peak=" + peak);
                    }
                    catch (Exception ex) { Logger.LogWarning("CEGA pixels " + ex.Message); }
                });
            }
            catch { pending = false; throw; }
        }
        private void OnGUI()
        {
            if (!preview || observed == null || observed.targetTexture == null || !observed.targetTexture.IsCreated()) return;
            GUI.DrawTexture(new Rect(16, 48, 320, 240), observed.targetTexture, ScaleMode.ScaleToFit, false);
            GUI.Label(new Rect(16, 24, 360, 24), "CEGA raw BodyCam (F8: toggle)");
        }
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8)) preview = !preview;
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
                // Read-only inspection: never modify unrelated ship monitor materials.
                var materials = renderer.sharedMaterials;
                int repaired = 0;
                var original = onMaterial == null ? null : onMaterial.GetValue(receiver) as Material;
                int slotIndex = monitorIndex == null ? -1 : (int)monitorIndex.GetValue(receiver);
                if (original != null && slotIndex >= 0 && slotIndex < materials.Length)
                {
                    var active = materials[slotIndex];
                    bool same = active == original;
                    var block = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block, slotIndex);
                    string binding = "shader=" + original.shader.name + " index=" + slotIndex + " activeOriginal=" + same +
                        " mainMatches=" + (original.mainTexture == cam.targetTexture) + " blockEmpty=" + block.isEmpty;
                    if (binding != lastBinding) { lastBinding = binding; Logger.LogInfo("CEGA binding " + binding); }
                    if (repairBinding.Value && on && !blocked && same && block.isEmpty && original.mainTexture != cam.targetTexture)
                    {
                        original.mainTexture = cam.targetTexture;
                        repaired++;
                        Logger.LogInfo("CEGA binding restored original mainTexture");
                    }
                }
                for (int index = 0; index < materials.Length; index++)
                {
                    var material = materials[index];
                    if (material == null) continue;
                    foreach (string slot in Slots)
                    {
                        if (!material.HasProperty(slot)) continue;
                        var existing = material.GetTexture(slot);
                        Logger.LogInfo("CEGA monitor renderer=" + renderer.name + " index=" + index + " material=" + material.name + " slot=" + slot + " texture=" +
                            (existing == null ? "null" : existing.name) + " matches=" + (existing == cam.targetTexture));
                    }
                }
                if (rendered > 0 && on && !blocked && Time.unscaledTime >= nextSample)
                {
                    nextSample = Time.unscaledTime + 5f;
                    Sample(cam, receiver);
                }
                Logger.LogInfo("CEGA monitor frames=" + rendered + " powered=" + on + " blanked=" + blocked + " repaired=" + repaired);
            }
            catch (Exception ex) { Logger.LogWarning("CEGA monitor diagnostic: " + ex.Message); }
        }
    }
}
