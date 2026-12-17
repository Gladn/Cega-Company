using System;

namespace CEGACompany
{
    public static class BodyCamFeed
    {
        public const float HeadX = 0.07f;
        public const float HeadY = 0f;
        public const float HeadZ = 0.125f;

        public static int WallSlot(int externalSlot, int currentSlot, int count, bool currentIsWall)
        {
            if (count < 1) return -1;
            if (externalSlot >= 0 && externalSlot < count) return externalSlot;
            if (currentIsWall && currentSlot >= 0 && currentSlot < count) return currentSlot;
            if (count > 2) return 2;
            return -1;
        }

        internal static bool CopyOriginalFeed<T>(T[] oldScreen, int oldSlot, T[] newScreen, int newSlot)
        {
            if (oldSlot < 0 || oldSlot >= oldScreen.Length || newSlot < 0 || newSlot >= newScreen.Length)
                return false;
            if (ReferenceEquals(oldScreen, newScreen) && oldSlot == newSlot) return false;
            oldScreen[oldSlot] = newScreen[newSlot];
            return true;
        }

        public static bool MustRebuild(bool cameraAlive, bool wallAlive, bool textureReady)
        {
            return !cameraAlive || !wallAlive || !textureReady;
        }

        public static int LivingIndex(int radar, int local, int count, Func<int, bool> alive)
        {
            if (count < 1 || alive == null) return -1;
            if (radar >= 0 && radar < count && alive(radar)) return radar;
            if (local >= 0 && local < count && alive(local)) return local;
            for (int index = 0; index < count; index++) if (alive(index)) return index;
            return -1;
        }

        public static int ViewIndex(int living, int local, int count)
        {
            if (living >= 0) return living;
            if (local >= 0 && local < count) return local;
            return -1;
        }

        public static int OtherPlayer(int targeted, int local, int count, Func<int, bool> usable)
        {
            if (count <= 1 || targeted < 0 || targeted >= count) return targeted;
            if (local < 0 || local >= count || targeted != local) return targeted;
            for (int step = 1; step < count; step++)
            {
                int index = (local + step) % count;
                if (usable != null && usable(index)) return index;
            }
            return targeted;
        }

        public struct FeedFacts
        {
            public bool TextureCreated;
            public bool TextureMatches;
            public bool SlotInRange;
            public bool MaterialPresent;
            public bool TargetMatches;
        }

        public static string TextureStage(FeedFacts facts)
        {
            return facts.TextureCreated ? "ready" : "texture_not_created";
        }

        public static string BindingStage(FeedFacts facts)
        {
            if (!facts.SlotInRange) return "slot_out_of_range";
            if (!facts.MaterialPresent) return "material_missing";
            if (!facts.TextureMatches) return "texture_mismatch";
            return "ready";
        }

        public static bool Technical(FeedFacts facts)
        {
            return facts.TextureCreated && facts.TextureMatches && facts.SlotInRange && facts.MaterialPresent && facts.TargetMatches;
        }

        public struct ObservedFeed
        {
            public bool ReceiverPresent;
            public bool ActualKnown;
            public bool TargetMatches;
            public bool RedirectAccepted;
            public bool TextureCreated;
            public bool MaterialPresent;
            public bool MaterialMatches;
            public bool TextureMatches;
            public bool Powered;
            public bool IntentionallyOff;
        }

        public static string TechnicalReason(ObservedFeed facts)
        {
            if (!facts.ReceiverPresent) return "receiver_missing";
            if (facts.IntentionallyOff || !facts.Powered) return "disabled_by_design";
            if (!facts.ActualKnown) return "target_unverified";
            if (!facts.TargetMatches && !facts.RedirectAccepted) return "target_mismatch";
            if (!facts.TextureCreated) return "texture_not_created";
            if (!facts.MaterialPresent) return "material_missing";
            if (!facts.MaterialMatches) return "material_mismatch";
            if (!facts.TextureMatches) return "texture_mismatch";
            return null;
        }

        public static int KeepRenderers(int count, int destroyed, bool targetAlive)
        {
            if (!targetAlive) return 0;
            if (count < 0) count = 0;
            if (destroyed < 0) destroyed = 0;
            if (destroyed > count) destroyed = count;
            return count - destroyed;
        }

        public static string SafeTargetLabel(bool targetAlive)
        {
            return targetAlive ? "target_present" : "target_missing";
        }

        public static string Readiness(bool receiverPresent, bool cameraEnabled, bool textureReady, bool rendererReady)
        {
            if (!receiverPresent || !cameraEnabled) return "receiver_off";
            if (!textureReady) return "texture_missing";
            if (!rendererReady) return "renderer_missing";
            return "ready";
        }

        public struct FeedKey
        {
            public int Player;
            public int Actual;
            public int Attachment;
            public int Mode;
        }

        public static bool SameFeed(FeedKey left, FeedKey right)
        {
            return left.Player == right.Player && left.Actual == right.Actual && left.Attachment == right.Attachment && left.Mode == right.Mode;
        }

        public static int NextRevision(int revision, bool hadKey, FeedKey previous, FeedKey next)
        {
            if (!hadKey) return revision < 1 ? 1 : revision;
            if (SameFeed(previous, next)) return revision;
            if (revision == int.MaxValue) return 1;
            return revision + 1;
        }

        public static int SelectedIndex(int radar, int local, int count)
        {
            if (count < 1) return -1;
            if (radar >= 0 && radar < count) return radar;
            if (local >= 0 && local < count) return local;
            return -1;
        }

        public static string Transition(bool awaiting, int operationRevision, int feedRevision)
        {
            if (awaiting && feedRevision != operationRevision) return "superseded";
            return null;
        }

        public static bool AcceptRedirect(bool desiredDead, bool sameObject, bool actualIsLocalSpectator, bool actualIsMimicOfDesired)
        {
            if (!desiredDead || sameObject) return false;
            return actualIsLocalSpectator || actualIsMimicOfDesired;
        }

        public static string Inspect(bool receiverEnabled, bool objectActive, bool lensEnabled, bool texturePresent, bool textureCreated, bool rendererPresent, bool materialMatches, bool targetAccepted, bool intentionallyOff)
        {
            if (intentionallyOff) return "disabled_by_design";
            if (!receiverEnabled || !objectActive) return "receiver_off";
            if (!lensEnabled) return "camera_disabled";
            if (!texturePresent) return "texture_missing";
            if (!textureCreated) return "texture_not_created";
            if (!rendererPresent) return "monitor_not_found";
            if (!materialMatches) return "texture_mismatch";
            if (!targetAccepted) return "target_mismatch";
            return null;
        }

        public static bool TechnicalHealthy(ObservedFeed facts)
        {
            return TechnicalReason(facts) == null;
        }

        public static string RenderStage(bool cullReturned, bool renderBegan, bool renderEnded, bool sameTexture, float ageSeconds, float maxAgeSeconds)
        {
            if (!cullReturned) return "cull_not_called";
            if (!renderBegan) return "render_not_observed";
            if (!renderEnded) return "render_end_missing";
            if (ageSeconds > maxAgeSeconds) return "render_stale";
            if (!sameTexture) return "texture_replaced";
            return "hdrp_callback";
        }

        public const int ExpectedNameGuards = 2;
        public const float RenderWaitSeconds = 1f;

        public static string NameGuardStatus(int replacements)
        {
            return replacements == ExpectedNameGuards ? "guarded" : "compatibility_unconfirmed";
        }

        public static string CullingFaultReason(bool nullReference, bool targetMissing)
        {
            return "culling_exception";
        }

        public static bool SuppressCullingException(bool nullReference, bool targetMissing, bool nameGuardConfirmed)
        {
            return false;
        }

        public static int CamerasReached(int total, int bodyIndex, bool targetDestroyed, bool guardConfirmed)
        {
            if (total < 0) total = 0;
            if (!targetDestroyed || guardConfirmed) return total;
            if (bodyIndex < 0 || bodyIndex >= total) return total;
            return bodyIndex + 1;
        }

        public static bool RenderExpected(string cameraStatus)
        {
            return cameraStatus == "Rendering";
        }

        public static string DecideRecovery(string technicalReason, bool passReady, float waitedSeconds, float limitSeconds)
        {
            if (technicalReason == "disabled_by_design") return "idle";
            if (technicalReason != null) return "failed";
            if (passReady) return "rendered";
            if (waitedSeconds >= limitSeconds) return "failed";
            return "waiting_for_render";
        }

        public static bool IsFaceBone(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.Equals("spine.004", StringComparison.OrdinalIgnoreCase)) return true;
            if (name.Equals("spine.004_end", StringComparison.OrdinalIgnoreCase)) return true;
            if (name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("jaw", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return name.StartsWith("eye", StringComparison.OrdinalIgnoreCase);
        }
    }

    public sealed class RecoverySeries
    {
        public int Attempts;
        public bool Exhausted;
        public int Generation;
        public float NextDue;
        public bool TerminalNoted;

        public bool Allow(float now, bool manual, int generation)
        {
            if (generation != Generation)
            {
                Generation = generation;
                Attempts = 0;
                Exhausted = false;
                TerminalNoted = false;
                NextDue = 0f;
            }
            if (manual) return true;
            if (Exhausted) return false;
            return now >= NextDue;
        }

        public string Fail(float now)
        {
            Attempts++;
            if (Attempts >= 6)
            {
                Exhausted = true;
                NextDue = float.PositiveInfinity;
                return "exhausted";
            }
            float wait = Attempts == 1 ? 0.5f : Attempts == 2 ? 1f : Attempts == 3 ? 2f : Attempts == 4 ? 5f : 15f;
            NextDue = now + wait;
            return "failed";
        }

        public void Succeed()
        {
            Attempts = 0;
            Exhausted = false;
            TerminalNoted = false;
            NextDue = 0f;
        }
    }

    public sealed class RecoveryDispatch
    {
        public readonly RecoverySeries Series = new RecoverySeries();
        public int Heavy;
        public int OperationRevision;
        public string LastFingerprint = "";
        public string LastTrigger = "";

        public bool Admit(string trigger, bool manual, bool broken, string fingerprint, int generation, float now)
        {
            LastTrigger = trigger ?? "";
            if (generation != Series.Generation) Series.Allow(now, false, generation);
            if (Series.Exhausted && broken && fingerprint != LastFingerprint)
            {
                Series.Exhausted = false;
                Series.Attempts = 0;
                Series.NextDue = 0f;
                Series.TerminalNoted = false;
            }
            LastFingerprint = fingerprint ?? "";
            if (!broken && !manual) return false;
            bool allowed = Series.Allow(now, manual, generation);
            if (allowed && broken) Heavy++;
            return allowed;
        }

        public string Finish(bool healthy, float now)
        {
            if (healthy)
            {
                Series.Succeed();
                return "succeeded";
            }
            return Series.Fail(now);
        }

        public float RenderWaitStart;
        public bool AwaitingRender;

        public void ArmRenderWait(float now)
        {
            if (AwaitingRender) return;
            AwaitingRender = true;
            RenderWaitStart = now;
        }

        public void ClearRenderWait()
        {
            AwaitingRender = false;
            RenderWaitStart = 0f;
        }

        public string FinishRender(string decision, float now)
        {
            if (decision == "rendered")
            {
                Series.Succeed();
                ClearRenderWait();
                return "rendered";
            }
            if (decision == "waiting_for_render") return decision;
            if (decision == "idle")
            {
                ClearRenderWait();
                return "idle";
            }
            ClearRenderWait();
            return Series.Fail(now);
        }
    }

    public sealed class RenderPassTracker
    {
        public int ReceiverId;
        public int CameraId;
        public int TextureId;
        public int TargetGeneration;
        public int PassId;
        public int Frame;
        public int Stage;
        public float StartedAt;
        public float CompletedAt;
        public bool CullingFailed;
        public string RejectReason = "";

        int nextPass;
        int donePass;
        bool open;
        bool began;
        bool failed;
        bool completed;
        int openReceiver;
        int openCamera;
        int openTexture;
        int openGeneration;
        int openFrame;
        float openStarted;
        int doneReceiver;
        int doneCamera;
        int doneTexture;
        int doneGeneration;
        float doneStarted;
        float doneCompleted;

        public void Reset()
        {
            ReceiverId = 0;
            CameraId = 0;
            TextureId = 0;
            TargetGeneration = 0;
            PassId = 0;
            Frame = 0;
            Stage = 0;
            StartedAt = 0f;
            CompletedAt = 0f;
            CullingFailed = false;
            RejectReason = "";
            nextPass = 0;
            donePass = 0;
            open = false;
            began = false;
            failed = false;
            completed = false;
            openStarted = 0f;
            doneStarted = 0f;
            doneCompleted = 0f;
        }

        public void ObserveCull(int receiver, int camera, int texture, int generation, int frame, float now)
        {
            nextPass++;
            open = true;
            began = false;
            failed = false;
            CullingFailed = false;
            RejectReason = "";
            openReceiver = receiver;
            openCamera = camera;
            openTexture = texture;
            openGeneration = generation;
            openFrame = frame;
            openStarted = now;
            ReceiverId = receiver;
            CameraId = camera;
            TextureId = texture;
            TargetGeneration = generation;
            PassId = nextPass;
            Frame = frame;
            Stage = 1;
            StartedAt = now;
        }

        public void ObserveBegin(int receiver, int camera, int texture, int generation, int frame, float now)
        {
            if (!Accept(receiver, camera, texture, generation, "begin_without_pass")) return;
            if (frame < openFrame || frame > openFrame + 1)
            {
                RejectReason = "frame_mismatch";
                return;
            }
            began = true;
            Stage = 2;
            Frame = frame;
        }

        public void ObserveEnd(int receiver, int camera, int texture, int generation, int frame, float now)
        {
            if (!open || failed || !began)
            {
                if (RejectReason.Length == 0) RejectReason = "end_without_pass";
                return;
            }
            if (!Same(receiver, camera, texture, generation)) return;
            if (frame < openFrame || frame > openFrame + 1)
            {
                RejectReason = "frame_mismatch";
                return;
            }
            Stage = 3;
            Frame = frame;
            CompletedAt = now;
            completed = true;
            donePass = nextPass;
            doneReceiver = openReceiver;
            doneCamera = openCamera;
            doneTexture = openTexture;
            doneGeneration = openGeneration;
            doneStarted = openStarted;
            doneCompleted = now;
            open = false;
            began = false;
            failed = false;
            CullingFailed = false;
            RejectReason = "";
        }

            public void FailCulling()
        {
            failed = true;
            CullingFailed = true;
            open = false;
            began = false;
            Stage = 0;
            RejectReason = BodyCamFeed.CullingFaultReason(true, false);
        }

        public bool HasFreshPass(int receiver, int camera, int texture, int generation, float startedAfter, float now, float maxAge)
        {
            if (!completed || CullingFailed || failed || open) return false;
            if (donePass != nextPass) return false;
            if (receiver != doneReceiver || camera != doneCamera || texture != doneTexture || generation != doneGeneration) return false;
            if (doneStarted < startedAfter) return false;
            if (now - doneCompleted > maxAge) return false;
            return true;
        }

        public bool HasRecentValidPass(int receiver, int camera, int texture, int generation, float now, float maxAge)
        {
            if (donePass == 0) return false;
            if (receiver != doneReceiver || camera != doneCamera || texture != doneTexture || generation != doneGeneration) return false;
            if (now - doneCompleted > maxAge) return false;
            return true;
        }

        public string PendingReason()
        {
            if (RejectReason.Length != 0) return RejectReason;
            if (CullingFailed) return "cull_failed";
            if (began) return "render_end_missing";
            if (open) return "render_not_observed";
            if (completed) return "render_stale";
            return "cull_not_called";
        }

        bool Accept(int receiver, int camera, int texture, int generation, string missing)
        {
            if (!open || failed)
            {
                if (RejectReason.Length == 0) RejectReason = missing;
                return false;
            }
            return Same(receiver, camera, texture, generation);
        }

        bool Same(int receiver, int camera, int texture, int generation)
        {
            if (receiver != openReceiver || camera != openCamera)
            {
                RejectReason = "camera_mismatch";
                return false;
            }
            if (texture != openTexture)
            {
                RejectReason = "texture_replaced";
                return false;
            }
            if (generation != openGeneration)
            {
                RejectReason = "target_replaced";
                return false;
            }
            return true;
        }
    }

    public struct LightSnapshot
    {
        public bool HasSun;
        public bool SunEnabled;
        public bool HasIndirect;
        public bool IndirectEnabled;
        public bool HasVolume;
        public float VolumeWeight;
        public bool HasScale;
        public float ScaleX;
        public float ScaleY;
        public float ScaleZ;
        public bool HasDimmer;
        public float Dimmer;
    }

    public sealed class LightingTransaction
    {
        public bool Open;
        public LightSnapshot Baseline;

        public bool Begin(LightSnapshot current)
        {
            if (Open) return false;
            Baseline = current;
            Open = true;
            return true;
        }

        public bool TryEnd(out LightSnapshot baseline)
        {
            baseline = Baseline;
            if (!Open) return false;
            Open = false;
            return true;
        }
    }
}
