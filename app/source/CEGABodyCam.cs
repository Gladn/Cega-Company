using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.bodycam", "CEGA Body Cam", "1.1.10")]
    [BepInDependency("Zaggy1024.OpenBodyCams", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class BodyCam : BaseUnityPlugin
    {
        private static FieldInfo cameraTransform;
        private static FieldInfo cameraLens;
        private static FieldInfo attachmentPoint;
        private static FieldInfo currentPlayer;
        private static FieldInfo allBodyCams;
        private static FieldInfo renderersToHide;
        private static FieldInfo actualTarget;
        private static FieldInfo monitorRenderer;
        private static FieldInfo monitorMaterialIndex;
        private static FieldInfo monitorDisabledMaterial;
        private static FieldInfo monitorOnMaterial;
        private static FieldInfo monitorOffMaterial;
        private static FieldInfo monitorNoTargetMaterial;
        private static FieldInfo mainBodyCam;
        private static FieldInfo externalCamera;
        private static FieldInfo externalMaterial;
        private static FieldInfo replacedCamera;
        private static FieldInfo bodyCam;
        private static MethodInfo updateScreen;
        private static PropertyInfo betterMonitors;
        static bool betterMonitorsNoted;
        private static PropertyInfo forceInvalid;
        private static PropertyInfo forceEnable;
        private static PropertyInfo blanked;
        private static MethodInfo screenPowered;
        private static PropertyInfo cameraStatus;
        private static bool quitting;
        private static bool wasLanded;
        private static bool localWasDead;
        private static float nextRestore;
        private static Harmony harmony;
        private static int queuedReasons;
        private static ManualLogSource telemetry;
        private static readonly ConditionalWeakTable<object, FeedTarget> feeds = new ConditionalWeakTable<object, FeedTarget>();

        private sealed class FeedTarget
        {
            internal PlayerControllerB Player;
            internal bool AtEyes;
            internal Renderer LargeMonitor;
            internal int LargeSlot;
            internal float NextMonitorCheck;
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
            cameraLens = AccessTools.Field(component, "Camera");
            attachmentPoint = AccessTools.Field(component, "currentAttachmentPoint");
            currentPlayer = AccessTools.Field(component, "currentPlayer");
            allBodyCams = AccessTools.Field(component, "AllBodyCams");
            renderersToHide = AccessTools.Field(component, "currentRenderersToHide");
            actualTarget = AccessTools.Field(component, "currentActualTarget");
            monitorRenderer = AccessTools.Field(component, "MonitorRenderer");
            monitorMaterialIndex = AccessTools.Field(component, "MonitorMaterialIndex");
            monitorDisabledMaterial = AccessTools.Field(component, "MonitorDisabledMaterial");
            monitorOnMaterial = AccessTools.Field(component, "MonitorOnMaterial");
            monitorOffMaterial = AccessTools.Field(component, "MonitorOffMaterial");
            monitorNoTargetMaterial = AccessTools.Field(component, "MonitorNoTargetMaterial");
            updateScreen = AccessTools.Method(component, "UpdateScreenMaterial");
            mainBodyCam = AccessTools.Field(ship, "MainBodyCam");
            externalCamera = AccessTools.Field(ship, "ExternalCameraRenderer");
            externalMaterial = AccessTools.Field(ship, "ExternalCameraMaterial");
            replacedCamera = AccessTools.Field(ship, "CameraReplacedByBodyCam");
            bodyCam = AccessTools.Field(sync, "BodyCam");
            forceInvalid = AccessTools.Property(component, "ForceTargetInvalid");
            forceEnable = AccessTools.Property(component, "ForceEnableCamera");
            blanked = AccessTools.Property(component, "IsBlanked");
            screenPowered = AccessTools.Method(component, "IsScreenPowered", Type.EmptyTypes);
            if (frame == null || watch == null || place == null || cameraTransform == null || renderersToHide == null
                || monitorRenderer == null || monitorMaterialIndex == null || monitorDisabledMaterial == null
                || updateScreen == null || mainBodyCam == null || externalCamera == null || bodyCam == null
                || cameraLens == null || attachmentPoint == null || currentPlayer == null || allBodyCams == null
                || monitorOnMaterial == null || monitorOffMaterial == null || monitorNoTargetMaterial == null
                || replacedCamera == null || forceInvalid == null || blanked == null || screenPowered == null
                || externalMaterial == null)
                throw new MissingMemberException("OpenBodyCams 3.0.13 body cam API was not found.");
            betterMonitors = compatibility == null ? null : AccessTools.Property(compatibility, "BetterMonitorsEnabled");
            MethodInfo culling = AccessTools.Method(component, "ApplyCullingOverrides");
            harmony = new Harmony("cega.company.bodycam");
            try
            {
            cameraStatus = AccessTools.Property(component, "CameraStatus");
            if (culling != null)
            {
                harmony.Patch(culling, prefix: new HarmonyMethod(typeof(BodyCam), "RememberCull"), transpiler: new HarmonyMethod(typeof(BodyCam), "GuardCullingName"), finalizer: new HarmonyMethod(typeof(BodyCam), "NoteCullingException"));
                MethodInfo revertCull = AccessTools.Method(component, "RevertCullingOverrides");
                if (revertCull != null) harmony.Patch(revertCull, postfix: new HarmonyMethod(typeof(BodyCam), "RestoreCull"));
                else if (telemetry != null) telemetry.LogInfo("CEGA outcome: BodyCam.CullingStatus op=cam-cull stage=unsupported reason=revert_missing");
                if (telemetry != null) telemetry.LogInfo("CEGA outcome: BodyCam.CullingStatus op=cam-cull stage=" + BodyCamFeed.NameGuardStatus(nameGuards) + " reason=name_guards replacements=" + nameGuards.ToString());
            }
            else if (telemetry != null) telemetry.LogInfo("CEGA outcome: BodyCam.RenderStatus op=cam-cull stage=unsupported reason=compatibility_unsupported");
            MethodInfo cullHook = AccessTools.Method(component, "BeforeCullingAnyCamera");
            MethodInfo beginHook = AccessTools.Method(component, "BeforeRenderingAnyCamera");
            MethodInfo endHook = AccessTools.Method(component, "AfterRenderingAnyCamera");
            if (cullHook != null) harmony.Patch(cullHook, postfix: new HarmonyMethod(typeof(BodyCam), "ObserveCull"));
            if (beginHook != null) harmony.Patch(beginHook, postfix: new HarmonyMethod(typeof(BodyCam), "ObserveBegin"));
            if (endHook != null) harmony.Patch(endHook, postfix: new HarmonyMethod(typeof(BodyCam), "ObserveEnd"));
            MethodInfo applyRender = AccessTools.Method(component, "ApplyRenderingOverrides");
            MethodInfo revertRender = AccessTools.Method(component, "RevertRenderingOverrides");
            if (applyRender != null) harmony.Patch(applyRender, prefix: new HarmonyMethod(typeof(BodyCam), "RememberRender"), finalizer: new HarmonyMethod(typeof(BodyCam), "CloseRenderOnFailure"));
            if (revertRender != null) harmony.Patch(revertRender, postfix: new HarmonyMethod(typeof(BodyCam), "RestoreRender"));
            if ((applyRender == null || revertRender == null) && telemetry != null)
                telemetry.LogInfo("CEGA outcome: BodyCam.CullingStatus op=cam-cull stage=unsupported reason=render_revert_missing");
            if ((cullHook == null || beginHook == null || endHook == null) && telemetry != null)
                telemetry.LogInfo("CEGA outcome: BodyCam.RenderStatus op=cam-render stage=unsupported reason=callback_missing");
            harmony.Patch(place, postfix: new HarmonyMethod(typeof(BodyCam), "UseLargeRightMonitor"));
            Type antenna = AccessTools.TypeByName("OpenBodyCams.EnableMainBodyCam");
            MethodInfo stored = antenna == null ? null : AccessTools.Method(antenna, "OnDisable");
            if (stored != null) harmony.Patch(stored, prefix: new HarmonyMethod(typeof(BodyCam), "StoredAntennaKeepsTheView"));
            MethodInfo available = FindGetter("BodyCamsAreAvailable");
            if (available != null) harmony.Patch(available, prefix: new HarmonyMethod(typeof(BodyCam), "BodyCamStaysAvailable"));
            ForgetAntennaUpgrade();
            MethodInfo tick = AccessTools.Method(sync, "Update", Type.EmptyTypes);
            if (tick != null) harmony.Patch(tick, postfix: new HarmonyMethod(typeof(BodyCam), "KeepFeedInFacility"));
            MethodInfo toggle = AccessTools.Method(typeof(ManualCameraRenderer), "SwitchScreenOn", new[] { typeof(bool) });
            if (toggle != null) harmony.Patch(toggle, postfix: new HarmonyMethod(typeof(BodyCam), "RestoreAfterShipScreenToggle"));
            MethodInfo switchPlayer = AccessTools.Method(typeof(ManualCameraRenderer), "SwitchRadarTargetForward");
            if (switchPlayer != null) harmony.Patch(switchPlayer, postfix: new HarmonyMethod(typeof(BodyCam), "RestoreAfterPlayerSwitch"));
            MethodInfo switchPlayerRemote = AccessTools.Method(typeof(ManualCameraRenderer), "SwitchRadarTargetClientRpc");
            if (switchPlayerRemote != null) harmony.Patch(switchPlayerRemote, postfix: new HarmonyMethod(typeof(BodyCam), "RestoreAfterPlayerSwitch"));
            MethodInfo spectate = AccessTools.Method(typeof(StartOfRound), "SwitchCamera");
            if (spectate != null) harmony.Patch(spectate, postfix: new HarmonyMethod(typeof(BodyCam), "RestoreAfterSpectate"));
            harmony.Patch(frame, postfix: new HarmonyMethod(typeof(BodyCam), "ShowPlayerEyes"));
            harmony.Patch(frame, postfix: new HarmonyMethod(typeof(BodyCam), "FrameMimicLikePlayer"));
            harmony.Patch(AccessTools.Method(component, "OnDestroy", Type.EmptyTypes),
                prefix: new HarmonyMethod(typeof(BodyCam), "DetachRenderTarget"));
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                harmony = null;
                Logger.LogWarning("Body cam patches rolled back: " + error.Message);
                return;
            }
            Logger.LogInfo("Body cam stays on the large right monitor. Death keeps the spectator view, and the switch key changes it.");
        }

        private void OnDestroy()
        {
            passes.Reset();
            if (harmony != null) harmony.UnpatchSelf();
            harmony = null;
            quitting = false;
            wasLanded = false;
            localWasDead = false;
            queuedReasons = 0;
        }

        private void LateUpdate()
        {
            if (queuedReasons == 0) return;
            int reasons = queuedReasons;
            queuedReasons = 0;
            Recover(reasons);
        }

        static void Note(int reason)
        {
            queuedReasons |= reason;
        }

        static string ReasonText(int reasons)
        {
            string text = "";
            if ((reasons & 1) != 0) text += "switch ";
            if ((reasons & 2) != 0) text += "spectate ";
            if ((reasons & 4) != 0) text += "landing ";
            if ((reasons & 8) != 0) text += "death ";
            if ((reasons & 16) != 0) text += "respawn ";
            if ((reasons & 32) != 0) text += "stale ";
            return text.Trim();
        }

        private static void RestoreAfterPlayerSwitch()
        {
            Note(1);
        }

        private static void RestoreAfterSpectate()
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.localPlayerController == null || !round.localPlayerController.isPlayerDead) return;
            Note(2);
        }

        private void Update()
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null) return;
            bool landed = round.shipHasLanded;
            if (landed && !wasLanded) { camGeneration++; passes.Reset(); repair.ClearRenderWait(); Note(4); }
            wasLanded = landed;
            PlayerControllerB local = round.localPlayerController;
            bool dead = local != null && local.isPlayerDead;
            if (dead && !localWasDead) { passes.Reset(); repair.ClearRenderWait(); Note(8); }
            if (localWasDead && local != null && !dead) { camGeneration++; passes.Reset(); repair.ClearRenderWait(); Note(16); }
            localWasDead = dead;
        }

        private static int recoverOp;
        private static int failedRecovers;
        private static int camGeneration;
        private static int feedRevision = 1;
        private static bool feedKnown;
        private static BodyCamFeed.FeedKey feedKey;
        private static int nameGuards;
        private static readonly RecoveryDispatch repair = new RecoveryDispatch();
        private static readonly RenderPassTracker passes = new RenderPassTracker();

        private static void Recover(int reasons)
        {
            if (quitting || mainBodyCam == null) return;
            bool manual = (reasons & 1) != 0;
            float now = Time.unscaledTime;
            if (manual) repair.ClearRenderWait();
            Behaviour known = mainBodyCam == null ? null : mainBodyCam.GetValue(null) as Behaviour;
            int revision = known == null ? feedRevision : TargetGeneration(known);
            if (BodyCamFeed.Transition(repair.AwaitingRender, repair.OperationRevision, revision) == "superseded")
            {
                repair.ClearRenderWait();
                if (telemetry != null) telemetry.LogInfo("CEGA outcome: BodyCam.RecoveryCancelled op=cam-" + recoverOp.ToString() + " stage=cancelled reason=superseded trigger=superseded revision=" + revision.ToString() + " terminal=true");
            }
            else if (repair.AwaitingRender && !manual)
            {
                ConcludeFeed(known, now, "recover");
                return;
            }
            if (!repair.Admit(manual ? "switch" : "recover", manual, true, ObserveFingerprint(known), camGeneration, now))
            {
                if (repair.Series.Exhausted && !repair.Series.TerminalNoted)
                {
                    repair.Series.TerminalNoted = true;
                    Cam("BodyCam.RecoveryExhausted", "exhausted", "budget");
                }
                return;
            }
            recoverOp++;
            repair.OperationRevision = revision;
            try
            {
                Behaviour cam = mainBodyCam.GetValue(null) as Behaviour;
                if (cam == null)
                {
                    Type ship = AccessTools.TypeByName("OpenBodyCams.ShipObjects");
                    MethodInfo late = ship == null ? null : AccessTools.Method(ship, "LateInitialization");
                    if (late != null) late.Invoke(null, null);
                    cam = mainBodyCam.GetValue(null) as Behaviour;
                }
                if (cam == null)
                {
                    string missing = repair.Series.Fail(now);
                    failedRecovers = repair.Series.Attempts;
                    Cam("BodyCam.ReceiverStatus", "failed", "receiver_missing");
                    Cam("BodyCam.RecoverResult", missing, "receiver_missing");
                    return;
                }
                Cam("BodyCam.ReceiverStatus", cam.enabled ? "ready" : "enabled", "present");
                FeedTarget feed = FeedFor(cam);
                feed.LargeMonitor = null;
                feed.LargeSlot = -1;
                feed.NextMonitorCheck = 0f;
                if (!cam.enabled) cam.enabled = true;
                TurnReceiverOn();
                PlayerControllerB player = ChoosePlayer();
                feed.Player = player;
                if (player == null) Cam("BodyCam.TargetResult", "failed", "no_target");
                else
                {
                    MethodInfo setTarget = cam.GetType().GetMethod("SetTargetToPlayer", new[] { typeof(PlayerControllerB) });
                    if (setTarget == null) Cam("BodyCam.TargetResult", "failed", "target_method_missing");
                    else
                    {
                        setTarget.Invoke(cam, new object[] { player });
                        BodyCamFeed.ObservedFeed applied = ReadObserved(cam, feed, player);
                        bool accepted = applied.TargetMatches || applied.RedirectAccepted;
                        Cam("BodyCam.TargetResult", accepted ? "applied" : "failed", accepted ? (player.isPlayerDead ? "spectator" : "player") : "target_mismatch");
                    }
                    MethodInfo powered = cam.GetType().GetMethod("SetScreenPowered", new[] { typeof(bool) });
                    if (powered != null) powered.Invoke(cam, new object[] { true });
                }
                if (forceInvalid != null) forceInvalid.SetValue(cam, false, null);
                CheckMainMonitor(cam, feed);
                BodyCamFeed.ObservedFeed observed = ReadObserved(cam, feed, player);
                Cam("BodyCam.TextureStatus", observed.TextureCreated ? "ready" : "failed", observed.TextureCreated ? "present" : "texture_not_created");
                Cam("BodyCam.BindingResult", observed.TextureMatches && observed.MaterialMatches ? "applied" : "failed", !observed.MaterialMatches ? "material_mismatch" : observed.TextureMatches ? "match" : "texture_mismatch");
                repair.ArmRenderWait(now);
                ConcludeFeed(cam, now, manual ? "switch" : "recover");
            }
            catch (Exception error)
            {
                string failed = repair.Series.Fail(now);
                failedRecovers = repair.Series.Attempts;
                if (telemetry != null) telemetry.Log(BepInEx.Logging.LogLevel.Error, error);
                Cam("BodyCam.RecoverResult", "failed", "exception");
            }
        }

        private static PlayerControllerB ChoosePlayer()
        {
            StartOfRound round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return null;
            PlayerControllerB[] players = round.allPlayerScripts;
            ManualCameraRenderer radar = externalCamera == null ? null : externalCamera.GetValue(null) as ManualCameraRenderer;
            int radarIndex = -1;
            int localIndex = -1;
            for (int index = 0; index < players.Length; index++)
            {
                if (players[index] == null) continue;
                if (radar != null && players[index] == radar.targetedPlayer) radarIndex = index;
                if (players[index] == round.localPlayerController) localIndex = index;
            }
            int chosen = BodyCamFeed.SelectedIndex(radarIndex, localIndex, players.Length);
            if (chosen < 0) return null;
            return players[chosen];
        }

        private static void UseLargeRightMonitor()
        {
            Behaviour receiver = mainBodyCam.GetValue(null) as Behaviour;
            if (quitting || receiver == null) return;
            CheckMainMonitor(receiver, FeedFor(receiver));
            TurnReceiverOn();
        }

        private static bool StoredAntennaKeepsTheView()
        {
            if (quitting || mainBodyCam.GetValue(null) as Behaviour == null) return true;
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

        static void Cam(string type, string stage, string reason)
        {
            if (telemetry != null) telemetry.LogInfo("CEGA outcome: " + type + " op=cam-" + recoverOp.ToString() + " stage=" + stage + " reason=" + reason);
        }

        static IEnumerable<CodeInstruction> GuardCullingName(IEnumerable<CodeInstruction> instructions)
        {
            int seen = 0;
            MethodInfo name = AccessTools.Property(typeof(UnityEngine.Object), "name").GetGetMethod();
            MethodInfo safe = AccessTools.Method(typeof(BodyCam), "SafeName");
            foreach (CodeInstruction instruction in instructions)
            {
                if (name != null && instruction.Calls(name))
                {
                    seen++;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = safe;
                }
                yield return instruction;
            }
            nameGuards = seen;
        }

        static string SafeName(UnityEngine.Object target)
        {
            return BodyCamFeed.SafeTargetLabel(target != null);
        }

        static Exception NoteCullingException(Exception __exception)
        {
            if (__exception == null) return null;
            RestoreCull();
            passes.FailCulling();
            bool missing = false;
            if (telemetry != null) telemetry.LogWarning("CEGA outcome: BodyCam.CullingStatus op=cam-cull stage=failed reason=" + BodyCamFeed.CullingFaultReason(__exception is NullReferenceException, missing));
            if (BodyCamFeed.SuppressCullingException(__exception is NullReferenceException, missing, nameGuards == BodyCamFeed.ExpectedNameGuards)) return null;
            return __exception;
        }

        static readonly LightingTransaction cullLights = new LightingTransaction();
        static readonly LightingTransaction renderLights = new LightingTransaction();
        static HeldLight cullHeld;
        static HeldLight renderHeld;
        static bool lightFieldsReady;
        static PropertyInfo dayInstance;
        static FieldInfo sunDirectField;
        static FieldInfo sunIndirectField;
        static FieldInfo sunRootField;
        static FieldInfo indirectDataField;
        static FieldInfo blackSkyField;
        static PropertyInfo volumeWeight;
        static PropertyInfo lightDimmer;

        static void EnsureLightFields()
        {
            if (lightFieldsReady) return;
            lightFieldsReady = true;
            Type day = AccessTools.TypeByName("TimeOfDay");
            if (day != null)
            {
                dayInstance = AccessTools.Property(day, "Instance");
                sunDirectField = AccessTools.Field(day, "sunDirect");
                sunIndirectField = AccessTools.Field(day, "sunIndirect");
                sunRootField = AccessTools.Field(day, "sunRootTransform");
                indirectDataField = AccessTools.Field(day, "indirectLightData");
            }
            blackSkyField = AccessTools.Field(typeof(StartOfRound), "blackSkyVolume");
        }

        static object Day()
        {
            EnsureLightFields();
            return dayInstance == null ? null : dayInstance.GetValue(null, null);
        }

        static void RememberCull()
        {
            HeldLight read = ReadCull();
            if (!cullLights.Begin(read.Values)) return;
            cullHeld = read;
        }

        static void RestoreCull()
        {
            LightSnapshot values;
            if (!cullLights.TryEnd(out values) || cullHeld == null) return;
            WriteCull(cullHeld, values);
            cullHeld = null;
        }

        static void RememberRender()
        {
            HeldLight read = ReadRender();
            if (!renderLights.Begin(read.Values)) return;
            renderHeld = read;
        }

        static void RestoreRender()
        {
            LightSnapshot values;
            if (!renderLights.TryEnd(out values) || renderHeld == null) return;
            WriteRender(renderHeld, values);
            renderHeld = null;
        }

        static Exception CloseRenderOnFailure(Exception __exception)
        {
            if (__exception != null) RestoreRender();
            return __exception;
        }

        static HeldLight ReadCull()
        {
            HeldLight read = new HeldLight();
            object day = Day();
            if (day != null)
            {
                read.Sun = sunDirectField == null ? null : sunDirectField.GetValue(day) as Light;
                read.Values.HasSun = read.Sun != null;
                if (read.Sun != null) read.Values.SunEnabled = read.Sun.enabled;
                read.Indirect = sunIndirectField == null ? null : sunIndirectField.GetValue(day) as Light;
                read.Values.HasIndirect = read.Indirect != null;
                if (read.Indirect != null) read.Values.IndirectEnabled = read.Indirect.enabled;
                read.Root = sunRootField == null ? null : sunRootField.GetValue(day) as Transform;
                read.Values.HasScale = read.Root != null;
                if (read.Root != null)
                {
                    read.Values.ScaleX = read.Root.localScale.x;
                    read.Values.ScaleY = read.Root.localScale.y;
                    read.Values.ScaleZ = read.Root.localScale.z;
                }
            }
            StartOfRound round = StartOfRound.Instance;
            object volume = round == null || blackSkyField == null ? null : blackSkyField.GetValue(round);
            read.Volume = volume as UnityEngine.Object;
            read.Values.HasVolume = read.Volume != null;
            if (read.Volume != null)
            {
                if (volumeWeight == null) volumeWeight = AccessTools.Property(read.Volume.GetType(), "weight");
                if (volumeWeight != null) read.Values.VolumeWeight = (float)volumeWeight.GetValue(read.Volume, null);
            }
            return read;
        }

        static HeldLight ReadRender()
        {
            HeldLight read = new HeldLight();
            object day = Day();
            object data = day == null || indirectDataField == null ? null : indirectDataField.GetValue(day);
            read.Dimmer = data as UnityEngine.Object;
            read.Values.HasDimmer = read.Dimmer != null;
            if (read.Dimmer != null)
            {
                if (lightDimmer == null) lightDimmer = AccessTools.Property(read.Dimmer.GetType(), "lightDimmer");
                if (lightDimmer != null) read.Values.Dimmer = (float)lightDimmer.GetValue(read.Dimmer, null);
                else read.Values.HasDimmer = false;
            }
            return read;
        }

        static void WriteCull(HeldLight held, LightSnapshot values)
        {
            if (held.Sun != null && values.HasSun) held.Sun.enabled = values.SunEnabled;
            if (held.Indirect != null && values.HasIndirect) held.Indirect.enabled = values.IndirectEnabled;
            if (held.Root != null && values.HasScale) held.Root.localScale = new Vector3(values.ScaleX, values.ScaleY, values.ScaleZ);
            if (held.Volume != null && values.HasVolume && volumeWeight != null) volumeWeight.SetValue(held.Volume, values.VolumeWeight, null);
        }

        static void WriteRender(HeldLight held, LightSnapshot values)
        {
            if (held.Dimmer != null && values.HasDimmer && lightDimmer != null) lightDimmer.SetValue(held.Dimmer, values.Dimmer, null);
        }

        static string CameraStatusOf(Behaviour cam)
        {
            if (cam == null || cameraStatus == null) return "";
            object value = cameraStatus.GetValue(cam, null);
            return value == null ? "" : value.ToString();
        }

        sealed class HeldLight
        {
            public Light Sun;
            public Light Indirect;
            public Transform Root;
            public UnityEngine.Object Volume;
            public UnityEngine.Object Dimmer;
            public LightSnapshot Values;
        }

        static void ObserveCull(Camera camera) { Observe(camera, 1); }
        static void ObserveBegin(Camera camera) { Observe(camera, 2); }
        static void ObserveEnd(Camera camera) { Observe(camera, 3); }

        static void Observe(Camera camera, int step)
        {
            Behaviour receiver = mainBodyCam == null ? null : mainBodyCam.GetValue(null) as Behaviour;
            if (camera == null || receiver == null || cameraLens == null) return;
            Camera lens = cameraLens.GetValue(receiver) as Camera;
            if (lens == null || !ReferenceEquals(camera, lens)) return;
            int texture = camera.targetTexture == null ? 0 : camera.targetTexture.GetInstanceID();
            int generation = TargetGeneration(receiver);
            int frame = Time.frameCount;
            float now = Time.unscaledTime;
            int receiverId = receiver.GetInstanceID();
            int cameraId = camera.GetInstanceID();
            if (step == 1) passes.ObserveCull(receiverId, cameraId, texture, generation, frame, now);
            else if (step == 2) passes.ObserveBegin(receiverId, cameraId, texture, generation, frame, now);
            else passes.ObserveEnd(receiverId, cameraId, texture, generation, frame, now);
        }

        static int TargetGeneration(Behaviour receiver)
        {
            BodyCamFeed.FeedKey next = ReadKey(receiver);
            int revised = BodyCamFeed.NextRevision(feedRevision, feedKnown, feedKey, next);
            if (feedKnown && revised != feedRevision && telemetry != null)
                telemetry.LogInfo("CEGA outcome: BodyCam.TargetChanged op=cam-" + recoverOp.ToString() + " stage=changed reason=revision revision=" + revised.ToString());
            feedKnown = true;
            feedKey = next;
            feedRevision = revised;
            return feedRevision;
        }

        static BodyCamFeed.FeedKey ReadKey(Behaviour receiver)
        {
            BodyCamFeed.FeedKey key = new BodyCamFeed.FeedKey();
            if (receiver == null) return key;
            PlayerControllerB player = currentPlayer == null ? null : currentPlayer.GetValue(receiver) as PlayerControllerB;
            Transform actual = actualTarget == null ? null : actualTarget.GetValue(receiver) as Transform;
            Transform attachment = attachmentPoint == null ? null : attachmentPoint.GetValue(receiver) as Transform;
            key.Player = player == null ? 0 : player.GetInstanceID();
            key.Actual = actual == null ? 0 : actual.GetInstanceID();
            key.Attachment = attachment == null ? 0 : attachment.GetInstanceID();
            bool mimic = actual != null && actual.GetComponent<MaskedPlayerEnemy>() != null;
            if (mimic) key.Mode = 3;
            else if (player != null && player.isPlayerDead) key.Mode = 2;
            else if (player != null) key.Mode = 1;
            return key;
        }

        static bool CurrentPassReady(Behaviour cam, float now)
        {
            if (cam == null || cameraLens == null) return false;
            Camera lens = cameraLens.GetValue(cam) as Camera;
            if (lens == null || lens.targetTexture == null) return false;
            return passes.HasFreshPass(cam.GetInstanceID(), lens.GetInstanceID(), lens.targetTexture.GetInstanceID(), TargetGeneration(cam), repair.RenderWaitStart, now, BodyCamFeed.RenderWaitSeconds);
        }

        static bool CurrentFeedHealthy(Behaviour cam, float now)
        {
            if (cam == null || cameraLens == null) return false;
            Camera lens = cameraLens.GetValue(cam) as Camera;
            if (lens == null || lens.targetTexture == null) return false;
            return passes.HasRecentValidPass(cam.GetInstanceID(), lens.GetInstanceID(), lens.targetTexture.GetInstanceID(), TargetGeneration(cam), now, BodyCamFeed.RenderWaitSeconds);
        }

        static void ConcludeFeed(Behaviour cam, float now, string trigger)
        {
            if (cam == null)
            {
                string missing = repair.FinishRender("failed", now);
                if (missing == "failed" || missing == "exhausted") failedRecovers = repair.Series.Attempts;
                CamTrigger(missing, "receiver_missing", trigger);
                return;
            }
            FeedTarget feed = FeedFor(cam);
            string technical = BodyCamFeed.TechnicalReason(ReadObserved(cam, feed, feed.Player));
            bool passReady = technical == null && CurrentPassReady(cam, now);
            float waited = repair.AwaitingRender ? now - repair.RenderWaitStart : 0f;
            string decision = BodyCamFeed.DecideRecovery(technical, passReady, waited, BodyCamFeed.RenderWaitSeconds);
            string outcome = repair.FinishRender(decision, now);
            if (outcome == "rendered") failedRecovers = 0;
            else if (outcome == "failed" || outcome == "exhausted") failedRecovers = repair.Series.Attempts;
            string reason = decision == "rendered" ? "hdrp_callback" : decision == "waiting_for_render" ? passes.PendingReason() : decision == "idle" ? "disabled_by_design" : (technical ?? "render_timeout");
            CamTrigger(outcome, reason, trigger);
        }

        static void CamTrigger(string stage, string reason, string trigger)
        {
            string terminal = stage == "rendered" || stage == "exhausted" ? "true" : "false";
            if (telemetry != null) telemetry.LogInfo("CEGA outcome: BodyCam.RecoverResult op=cam-" + recoverOp.ToString() + " stage=" + stage + " reason=" + reason + " trigger=" + trigger + " revision=" + feedRevision.ToString() + " terminal=" + terminal);
        }

        static void PrepareCulling(object __instance)
        {
            if (__instance == null || renderersToHide == null) return;
            Renderer[] list = renderersToHide.GetValue(__instance) as Renderer[];
            Transform actual = actualTarget == null ? null : actualTarget.GetValue(__instance) as Transform;
            int count = list == null ? 0 : list.Length;
            int destroyed = 0;
            if (list != null) for (int i = 0; i < list.Length; i++) if (list[i] == null) destroyed++;
            int keep = BodyCamFeed.KeepRenderers(count, destroyed, actual != null);
            if (keep == count) return;
            Renderer[] compact = new Renderer[keep];
            int write = 0;
            if (actual != null && list != null)
                for (int i = 0; i < list.Length; i++) if (list[i] != null) compact[write++] = list[i];
            renderersToHide.SetValue(__instance, compact);
            if (telemetry != null) telemetry.LogInfo("CEGA outcome: BodyCam.CullingStatus op=cam-cull stage=pre reason=" + BodyCamFeed.SafeTargetLabel(actual != null) + " destroyed=" + destroyed.ToString());
        }

        static string ObserveFingerprint(Behaviour cam)
        {
            if (cam == null) return BodyCamFeed.Readiness(false, false, false, false);
            object lensObject = cameraLens == null ? null : cameraLens.GetValue(cam);
            Camera lens = lensObject as Camera;
            Renderer wall = null;
            Component component = cam as Component;
            if (component != null) wall = component.GetComponent<Renderer>();
            if (wall == null && monitorRenderer != null) wall = monitorRenderer.GetValue(cam) as Renderer;
            return BodyCamFeed.Readiness(true, cam.enabled, lens != null && lens.targetTexture != null, wall != null) + ":" + feedRevision.ToString();
        }

        static BodyCamFeed.ObservedFeed ReadObserved(Behaviour cam, FeedTarget feed, PlayerControllerB desired)
        {
            BodyCamFeed.ObservedFeed observed = new BodyCamFeed.ObservedFeed();
            observed.ReceiverPresent = cam != null;
            if (cam == null) return observed;
            observed.Powered = screenPowered != null && (bool)screenPowered.Invoke(cam, null);
            bool blank = blanked != null && (bool)blanked.GetValue(cam, null);
            observed.IntentionallyOff = !observed.Powered || (blank && desired == null);
            PlayerControllerB actual = currentPlayer == null ? null : currentPlayer.GetValue(cam) as PlayerControllerB;
            observed.ActualKnown = currentPlayer != null;
            observed.TargetMatches = desired != null && actual != null && ReferenceEquals(actual, desired);
            StartOfRound round = StartOfRound.Instance;
            bool localSpectator = desired != null && actual != null && round != null && ReferenceEquals(actual, round.localPlayerController) && !ReferenceEquals(actual, desired);
            Transform actualTransform = actualTarget == null ? null : actualTarget.GetValue(cam) as Transform;
            bool mimic = actualTransform != null && actualTransform.GetComponent<MaskedPlayerEnemy>() != null;
            observed.RedirectAccepted = BodyCamFeed.AcceptRedirect(desired != null && desired.isPlayerDead, desired != null && actual != null && ReferenceEquals(actual, desired), localSpectator, mimic);
            object lensObject = cameraLens == null ? null : cameraLens.GetValue(cam);
            Camera lens = lensObject as Camera;
            observed.TextureCreated = lens != null && lens.targetTexture != null && lens.targetTexture.IsCreated();
            Renderer wall = (cam as Component).GetComponent<Renderer>();
            if (wall == null && monitorRenderer != null) wall = monitorRenderer.GetValue(cam) as Renderer;
            int slot = feed == null ? -1 : feed.LargeSlot;
            Material material = null;
            if (wall != null && wall.sharedMaterials != null && slot >= 0 && slot < wall.sharedMaterials.Length) material = wall.sharedMaterials[slot];
            observed.MaterialPresent = material != null;
            observed.TextureMatches = material != null && lens != null && lens.targetTexture != null && material.mainTexture == lens.targetTexture;
            Material expected = null;
            if (monitorOnMaterial != null)
            {
                if (!observed.Powered) expected = monitorOffMaterial.GetValue(cam) as Material;
                else if (blank) expected = monitorNoTargetMaterial.GetValue(cam) as Material;
                else expected = monitorOnMaterial.GetValue(cam) as Material;
            }
            observed.MaterialMatches = material != null && (expected == null || ReferenceEquals(material, expected));
            return observed;
        }

        static string DescribeFeed(Behaviour cam, FeedTarget feed)
        {
            if (cam == null) return "receiver_missing";
            object lensObject = cameraLens == null ? null : cameraLens.GetValue(cam);
            Camera lens = lensObject as Camera;
            if (lens == null || lens.targetTexture == null) return "texture_missing";
            if (!lens.targetTexture.IsCreated()) return "texture_not_created";
            if (!lens.enabled) return "camera_disabled";
            Renderer wall = (cam as Component).GetComponent<Renderer>();
            if (wall == null && monitorRenderer != null) wall = monitorRenderer.GetValue(cam) as Renderer;
            if (wall == null) return "monitor_not_found";
            if (wall.sharedMaterials == null || wall.sharedMaterials.Length == 0) return "material_missing";
            if (feed == null || feed.LargeSlot < 0) return "binding_unverified";
            if (feed.LargeSlot >= wall.sharedMaterials.Length) return "slot_out_of_range";
            Material material = wall.sharedMaterials[feed.LargeSlot];
            if (material == null) return "material_missing";
            if (material.mainTexture != lens.targetTexture) return "texture_mismatch";
            return "ready";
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

        private static void CheckMainMonitor(Behaviour cam, FeedTarget feed)
        {
            if (betterMonitors != null && (bool)betterMonitors.GetValue(null, null))
            {
                if (!betterMonitorsNoted && telemetry != null)
                {
                    betterMonitorsNoted = true;
                    telemetry.LogInfo("CEGA outcome: BodyCam.BindingResult op=cam-monitor stage=unknown reason=adapter_unknown");
                }
                return;
            }
            if (forceEnable != null) forceEnable.SetValue(cam, true, null);
            Renderer wall = (cam as Component).GetComponent<Renderer>();
            if (wall == null) wall = monitorRenderer.GetValue(cam) as Renderer;
            ManualCameraRenderer external = externalCamera.GetValue(null) as ManualCameraRenderer;
            if (wall == null && external != null) wall = external.GetComponent<Renderer>();
            if (wall == null) return;
            Camera outside = null;
            if (external != null)
            {
                outside = external.cam;
                if (outside == null) outside = external.GetComponent<Camera>();
            }
            Material[] wallMaterials = wall.sharedMaterials;
            int externalSlot = outside == null ? -1 : MaterialIndex(wallMaterials, outside.targetTexture);
            Renderer currentRenderer = monitorRenderer.GetValue(cam) as Renderer;
            int currentSlot = (int)monitorMaterialIndex.GetValue(cam);
            int slot = BodyCamFeed.WallSlot(externalSlot, currentSlot, wallMaterials.Length, ReferenceEquals(currentRenderer, wall));
            if (slot < 0) return;
            if (feed.LargeMonitor != null && ReferenceEquals(feed.LargeMonitor, wall) && feed.LargeSlot == slot)
            {
                Material[] materials = wall.sharedMaterials;
                if (slot >= materials.Length) return;
                Material on = monitorOnMaterial.GetValue(cam) as Material;
                Camera lens = cameraLens.GetValue(cam) as Camera;
                if (on != null && lens != null && lens.targetTexture != null && on.mainTexture != lens.targetTexture)
                    on.mainTexture = lens.targetTexture;
                Material expected = on;
                if (!(bool)screenPowered.Invoke(cam, null))
                    expected = monitorOffMaterial.GetValue(cam) as Material;
                else if ((bool)blanked.GetValue(cam, null))
                {
                    Material noTarget = monitorNoTargetMaterial.GetValue(cam) as Material;
                    if (noTarget != null) expected = noTarget;
                }
                if (expected == null || materials[slot] == expected) return;
                monitorRenderer.SetValue(cam, wall);
                monitorMaterialIndex.SetValue(cam, slot);
                updateScreen.Invoke(cam, null);
                if (wall.sharedMaterials[slot] == expected)
                    telemetry.LogInfo("CEGA telemetry: bodycam monitor material restored.");
                return;
            }
            if (ReferenceEquals(currentRenderer, wall) && currentSlot != slot)
            {
                Material[] previous = currentRenderer.sharedMaterials;
                if (BodyCamFeed.CopyOriginalFeed(previous, currentSlot, wallMaterials, slot))
                    currentRenderer.sharedMaterials = previous;
                wallMaterials = wall.sharedMaterials;
            }
            Material showing = wallMaterials[slot];
            Material live = monitorOnMaterial.GetValue(cam) as Material;
            monitorRenderer.SetValue(cam, wall);
            monitorMaterialIndex.SetValue(cam, slot);
            if (showing != null && !ReferenceEquals(showing, live)) monitorDisabledMaterial.SetValue(cam, showing);
            if (external != null) replacedCamera.SetValue(null, external);
            feed.LargeMonitor = wall;
            feed.LargeSlot = slot;
            updateScreen.Invoke(cam, null);
            telemetry.LogInfo("CEGA telemetry: bodycam monitor=wall slot=" + slot);
        }

        private static void RestoreAfterShipScreenToggle(ManualCameraRenderer __instance)
        {
            if (quitting || !ReferenceEquals(__instance, replacedCamera.GetValue(null))) return;
            Behaviour cam = mainBodyCam.GetValue(null) as Behaviour;
            FeedTarget feed;
            if (cam == null || !feeds.TryGetValue(cam, out feed) || feed.LargeMonitor == null) return;
            float now = Time.unscaledTime;
            if (!repair.AwaitingRender)
            {
                if (!repair.Admit("ship", false, true, ObserveFingerprint(cam), camGeneration, now)) return;
                CheckMainMonitor(cam, feed);
                repair.ArmRenderWait(now);
            }
            ConcludeFeed(cam, now, "ship");
        }

        private static int MaterialIndex(Material[] materials, Texture texture)
        {
            if (texture == null) return -1;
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
            if (quitting || __instance == null) return;
            Behaviour cam = bodyCam.GetValue(__instance) as Behaviour;
            if (cam == null) return;
            FeedTarget feed = FeedFor(cam);
            if (ReferenceEquals(cam, mainBodyCam.GetValue(null)) && Time.unscaledTime >= feed.NextMonitorCheck)
            {
                feed.NextMonitorCheck = Time.unscaledTime + 0.5f;
                Camera watch = cameraLens == null ? null : cameraLens.GetValue(cam) as Camera;
                Renderer wallWatch = (cam as Component).GetComponent<Renderer>();
                if (wallWatch == null && monitorRenderer != null) wallWatch = monitorRenderer.GetValue(cam) as Renderer;
                BodyCamFeed.ObservedFeed watched = ReadObserved(cam, feed, feed.Player);
                bool materialMatches = watched.MaterialMatches && watched.TextureMatches;
                bool targetAccepted = watched.TargetMatches || watched.RedirectAccepted;
                string fault = BodyCamFeed.Inspect(cam.enabled, cam.gameObject.activeInHierarchy, watch != null && watch.enabled, watch != null && watch.targetTexture != null, watch != null && watch.targetTexture != null && watch.targetTexture.IsCreated(), wallWatch != null, materialMatches, targetAccepted, watched.IntentionallyOff);
                bool screenOff = fault == "disabled_by_design";
                bool broken = fault != null && !screenOff;
                bool renderMissing = fault == null && BodyCamFeed.RenderExpected(CameraStatusOf(cam)) && !CurrentFeedHealthy(cam, Time.unscaledTime);
                string fingerprint = ObserveFingerprint(cam);
                float now = Time.unscaledTime;
                if (screenOff)
                {
                    if (repair.AwaitingRender) ConcludeFeed(cam, now, "watchdog");
                }
                else if (repair.AwaitingRender)
                    ConcludeFeed(cam, now, "watchdog");
                else if ((broken || renderMissing) && repair.Admit("watchdog", false, true, fingerprint, camGeneration, now))
                {
                    if (broken) CheckMainMonitor(cam, feed);
                    repair.ArmRenderWait(now);
                    ConcludeFeed(cam, now, "watchdog");
                }
                else if (!broken && !renderMissing)
                    repair.Admit("watchdog", false, false, fingerprint, camGeneration, now);
            }
            if (feed.Player == null) feed.Player = currentPlayer.GetValue(cam) as PlayerControllerB;
            if (ShouldClearInvalid(feed.Player) && (bool)forceInvalid.GetValue(cam, null))
                forceInvalid.SetValue(cam, false, null);
            AttachToEyes(cam, feed);
            ReportFeed(feed);
        }

        private static void ShowPlayerEyes(object __instance, PlayerControllerB player)
        {
            if (quitting || __instance == null) return;
            FeedTarget feed = FeedFor(__instance);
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
            bool pose = feed.AtEyes;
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
            if (player == null) return false;
            if (!player.isPlayerDead) return player.gameplayCamera != null;
            if (player.redirectToEnemy != null) return true;
            StartOfRound round = StartOfRound.Instance;
            return round != null && round.spectateCamera != null;
        }

        private static void AttachToEyes(object component, FeedTarget feed)
        {
            feed.AtEyes = false;
            PlayerControllerB player = feed.Player;
            if (player == null || (player.isPlayerDead && player.redirectToEnemy != null)) return;
            Transform eyes = null;
            float fov = 66f;
            if (!player.isPlayerDead && player.gameplayCamera != null)
            {
                eyes = player.gameplayCamera.transform;
                fov = player.gameplayCamera.fieldOfView;
            }
            else if (player.isPlayerDead)
            {
                StartOfRound round = StartOfRound.Instance;
                Camera spectate = round == null ? null : round.spectateCamera;
                if (spectate != null)
                {
                    eyes = spectate.transform;
                    fov = spectate.fieldOfView;
                }
                else if (player.gameplayCamera != null)
                {
                    eyes = player.gameplayCamera.transform;
                    fov = player.gameplayCamera.fieldOfView;
                }
            }
            if (eyes == null) return;
            Transform camera = cameraTransform.GetValue(component) as Transform;
            if (camera == null) return;
            // OpenBodyCams moves its own camera container to this transform before rendering.
            if ((Transform)attachmentPoint.GetValue(component) != eyes) attachmentPoint.SetValue(component, eyes);
            camera.localPosition = Vector3.zero;
            camera.localRotation = Quaternion.identity;
            Camera lens = cameraLens.GetValue(component) as Camera;
            if (lens != null) lens.fieldOfView = fov;
            feed.AtEyes = true;
        }

        private void OnApplicationQuit()
        {
            quitting = true;
            Array cameras = allBodyCams == null ? null : allBodyCams.GetValue(null) as Array;
            if (cameras == null) return;
            foreach (object camera in cameras) DetachRenderTarget(camera);
        }

        private static void DetachRenderTarget(object __instance)
        {
            passes.Reset();
            if (__instance as Behaviour == null) return;
            Camera lens = cameraLens.GetValue(__instance) as Camera;
            if (lens == null || lens.targetTexture == null) return;
            RenderTexture texture = lens.targetTexture;
            lens.enabled = false;
            lens.targetTexture = null;
            Material screen = monitorOnMaterial.GetValue(__instance) as Material;
            if (screen != null && screen.mainTexture == texture) screen.mainTexture = null;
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
