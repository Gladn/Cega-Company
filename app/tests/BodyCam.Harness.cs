using System;
using CEGACompany;

static class BodyCamHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        string[] wall = { "map", "body", "outside" };
        Assert(BodyCamFeed.CopyOriginalFeed(wall, 1, wall, 2), "Two slots on one monitor wall were treated as the same screen.");
        wall[2] = "body";
        Assert(wall[0] == "map" && wall[1] == "outside" && wall[2] == "body", "Moving the body camera overwrote another monitor.");
        Assert(!BodyCamFeed.CopyOriginalFeed(wall, 2, wall, 2), "An already-correct slot was moved again.");
        Assert(!BodyCamFeed.CopyOriginalFeed(wall, -1, wall, 2), "A missing old monitor slot was used.");
        string[] oldSmall = { "body" };
        Assert(BodyCamFeed.CopyOriginalFeed(oldSmall, 0, wall, 1) && oldSmall[0] == "outside", "Separate monitor renderers did not transfer the feed.");
        Assert(BodyCamFeed.WallSlot(2, 0, 8, false) == 2, "The external camera slot on the monitor wall was ignored.");
        Assert(BodyCamFeed.WallSlot(-1, 2, 8, true) == 2, "The wall lost the slot it was already showing.");
        Assert(BodyCamFeed.WallSlot(-1, 0, 8, false) == 2, "A camera housing slot replaced the right monitor.");
        Assert(BodyCamFeed.WallSlot(-1, 0, 1, false) == -1, "A one-slot housing was used as the monitor wall.");
        bool[] usable = { false, true, false, true };
        Assert(BodyCamFeed.OtherPlayer(0, 0, 4, index => usable[index]) == 1, "Local target did not move to the next usable player.");
        Assert(BodyCamFeed.OtherPlayer(2, 0, 4, index => usable[index]) == 2, "Another player's feed was replaced.");
        Assert(BodyCamFeed.OtherPlayer(0, 0, 1, index => true) == 0, "Solo feed changed.");
        Assert(BodyCamFeed.OtherPlayer(0, 0, 4, index => false) == 0, "Missing crew invented a target.");
        Assert(BodyCamFeed.MustRebuild(false, true, true) && BodyCamFeed.MustRebuild(true, false, true) && BodyCamFeed.MustRebuild(true, true, false), "A dead camera, wall, or texture stayed on the monitor.");
        Assert(!BodyCamFeed.MustRebuild(true, true, true), "A live monitor was rebuilt.");
        bool[] living = { false, true, false };
        Assert(BodyCamFeed.LivingIndex(0, 2, 3, index => living[index]) == 1, "A dead radar target did not fall through to a living player.");
        Assert(BodyCamFeed.LivingIndex(1, 2, 3, index => living[index]) == 1, "A living radar target was replaced.");
        Assert(BodyCamFeed.LivingIndex(0, 0, 3, index => false) == -1, "A dead crew invented a view.");
        Assert(BodyCamFeed.ViewIndex(1, 0, 3) == 1, "A living view was replaced by the corpse.");
        Assert(BodyCamFeed.ViewIndex(-1, 0, 3) == 0, "A solo corpse lost the monitor.");
        Assert(BodyCamFeed.ViewIndex(-1, -1, 3) == -1, "An empty crew invented a view.");
        Assert(BodyCamFeed.Inspect(true, true, true, true, false, true, true, true, false) == "texture_not_created", "An uncreated texture looked healthy.");
        Assert(BodyCamFeed.Inspect(true, true, true, true, true, true, true, true, true) == "disabled_by_design", "A powered-off monitor was treated as a fault.");
        Assert(!BodyCamFeed.AcceptRedirect(true, false, false, false), "Any other player was accepted after a death.");
        Assert(BodyCamFeed.AcceptRedirect(true, false, true, false), "The local spectator was rejected.");
        Assert(BodyCamFeed.HeadX == 0.07f && BodyCamFeed.HeadY == 0f && BodyCamFeed.HeadZ == 0.125f, "Mimic camera left the player head offset.");
        Assert(BodyCamFeed.IsFaceBone("spine.004") && BodyCamFeed.IsFaceBone("Head") && BodyCamFeed.IsFaceBone("jaw") && BodyCamFeed.IsFaceBone("eye.L"), "Face bones stayed in the mimic feed.");
        Assert(!BodyCamFeed.IsFaceBone("spine.003") && !BodyCamFeed.IsFaceBone("Arm.L") && !BodyCamFeed.IsFaceBone("Suit"), "Suit or arms were treated as the face.");
        RecoverySeries recovery = new RecoverySeries();
        Assert(recovery.Allow(0f, false, 1), "A new recovery can start");
        for (int attempt = 0; attempt < 5; attempt++) Assert(recovery.Fail(attempt) == "failed", "A failure still has budget");
        Assert(recovery.Fail(10f) == "exhausted", "The sixth failure ends the series");
        Assert(!recovery.Allow(10000f, false, 1), "Exhaustion does not restart after 30 seconds");
        Assert(recovery.Allow(10000f, true, 1), "A manual switch is not delayed");
        Assert(recovery.Allow(0f, false, 2), "A new feed generation starts a new series");
        BodyCamFeed.FeedFacts mismatch = new BodyCamFeed.FeedFacts();
        mismatch.TextureCreated = true;
        mismatch.SlotInRange = true;
        mismatch.MaterialPresent = true;
        Assert(BodyCamFeed.TextureStage(mismatch) == "ready" && BodyCamFeed.BindingStage(mismatch) == "texture_mismatch" && !BodyCamFeed.Technical(mismatch), "A foreign texture is not a healthy feed");
        BodyCamFeed.ObservedFeed wrongTarget = ReadyObserved();
        wrongTarget.TargetMatches = false;
        Assert(BodyCamFeed.TechnicalReason(wrongTarget) == "target_mismatch" && !BodyCamFeed.TechnicalHealthy(wrongTarget), "A correct texture does not prove the player");
        BodyCamFeed.ObservedFeed unseen = ReadyObserved();
        unseen.ActualKnown = false;
        unseen.TargetMatches = false;
        Assert(BodyCamFeed.TechnicalReason(unseen) == "target_unverified", "An unread target is not success");
        RecoveryDispatch success = new RecoveryDispatch();
        Assert(success.Admit("watchdog", false, true, "texture_missing", 1, 0f), "A broken feed did not enter recovery");
        Assert(success.Finish(false, 0f) == "failed" && success.Series.Attempts == 1, "A failed watchdog did not spend one attempt");
        Assert(success.Admit("watchdog", false, true, "texture_missing", 1, 20f), "A later break was blocked");
        Assert(success.Finish(true, 20f) == "succeeded" && success.Series.Attempts == 0, "A confirmed repair kept the failure");
        string missingTexture = BodyCamFeed.Readiness(true, true, false, true);
        Assert(missingTexture == BodyCamFeed.Readiness(true, true, false, true) && missingTexture == "texture_missing", "The same camera state had two names");
        Assert(BodyCamFeed.KeepRenderers(4, 1, true) == 3 && BodyCamFeed.KeepRenderers(4, 1, false) == 0, "A destroyed target kept its renderer list");
        Assert(BodyCamFeed.RenderStage(false, false, false, true, 0f, 1f) == "cull_not_called", "A missing cull looked rendered");
        Assert(BodyCamFeed.RenderStage(true, false, false, true, 0f, 1f) == "render_not_observed", "Culling alone counted as a frame");
        Assert(BodyCamFeed.RenderStage(true, true, false, true, 0f, 1f) == "render_end_missing", "A begin without an end counted as a frame");
        Assert(BodyCamFeed.RenderStage(true, true, true, true, 2f, 1f) == "render_stale", "An old callback counted as the current frame");
        Assert(BodyCamFeed.RenderStage(true, true, true, false, 0f, 1f) == "texture_replaced", "A replaced texture counted as the same feed");
        Assert(BodyCamFeed.RenderStage(true, true, true, true, 0.2f, 1f) == "hdrp_callback", "The HDRP callback was not recognized");
        Assert(BodyCamFeed.SafeTargetLabel(false) == "target_missing", "A missing target exposed its name");
        RecoveryDispatch repair = new RecoveryDispatch();
        for (int i = 0; i < 6; i++)
        {
            Assert(repair.Admit("recover", false, true, missingTexture, 1, i * 20f), "Failure " + i + " enters the series");
            repair.Finish(false, i * 20f);
        }
        int heavy = repair.Heavy;
        string[] triggers = { "recover", "watchdog", "ship" };
        for (int i = 0; i < 1000; i++) Assert(!repair.Admit(triggers[i % 3], false, true, missingTexture, 1, 1000f), "A callback name restarted recovery");
        Assert(repair.Heavy == heavy, "Exhausted watchdog still repaired");
        Assert(repair.Admit("switch", true, true, missingTexture, 1, 1000f), "Manual switch stays available");
        Assert(repair.Admit("watchdog", false, true, BodyCamFeed.Readiness(true, false, false, true), 1, 1000f), "A real readiness change did not start a new series");
        Console.WriteLine("PASS: body cam stays on another player and keeps a mimic's suit in frame.");
    }

    static BodyCamFeed.ObservedFeed ReadyObserved()
    {
        BodyCamFeed.ObservedFeed facts = new BodyCamFeed.ObservedFeed();
        facts.ReceiverPresent = true;
        facts.ActualKnown = true;
        facts.TargetMatches = true;
        facts.TextureCreated = true;
        facts.MaterialPresent = true;
        facts.MaterialMatches = true;
        facts.TextureMatches = true;
        facts.Powered = true;
        return facts;
    }
}
