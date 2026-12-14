using System;
using CEGACompany;

static class BodyCamHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        bool[] usable = { false, true, false, true };
        Assert(BodyCamFeed.OtherPlayer(0, 0, 4, index => usable[index]) == 1, "Local target did not move to the next usable player.");
        Assert(BodyCamFeed.OtherPlayer(2, 0, 4, index => usable[index]) == 2, "Another player's feed was replaced.");
        Assert(BodyCamFeed.OtherPlayer(0, 0, 1, index => true) == 0, "Solo feed changed.");
        Assert(BodyCamFeed.OtherPlayer(0, 0, 4, index => false) == 0, "Missing crew invented a target.");
        Assert(BodyCamFeed.HeadX == 0.07f && BodyCamFeed.HeadY == 0f && BodyCamFeed.HeadZ == 0.125f, "Mimic camera left the player head offset.");
        Assert(BodyCamFeed.IsFaceBone("spine.004") && BodyCamFeed.IsFaceBone("Head") && BodyCamFeed.IsFaceBone("jaw") && BodyCamFeed.IsFaceBone("eye.L"), "Face bones stayed in the mimic feed.");
        Assert(!BodyCamFeed.IsFaceBone("spine.003") && !BodyCamFeed.IsFaceBone("Arm.L") && !BodyCamFeed.IsFaceBone("Suit"), "Suit or arms were treated as the face.");
        Console.WriteLine("PASS: body cam stays on another player and keeps a mimic's suit in frame.");
    }
}
