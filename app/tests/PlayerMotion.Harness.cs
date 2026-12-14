using System;
using CEGACompany;

static class PlayerMotionHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        Assert(Math.Abs(PlayerMotion.Speed(false, false, 5f) - 5f) < 0.001f, "Walk speed left the player's 5.");
        Assert(Math.Abs(PlayerMotion.Speed(true, false, 5f) - (5f / 1.5f)) < 0.001f, "Crouch speed left the player's divide by 1.5.");
        Assert(Math.Abs(PlayerMotion.Speed(false, true, 5f) - (5f * 2.25f)) < 0.001f, "Sprint speed left the player's 2.25 multiplier.");
        Assert(Math.Abs(PlayerMotion.Speed(true, true, 5f) - (5f / 1.5f)) < 0.001f, "Crouch lost to sprint.");
        Assert(Math.Abs(PlayerMotion.AppliedSpeed(0, 5f)) < 0.001f, "A stopped mimic was given a walk speed.");
        Assert(PlayerMotion.Gait(0f, false, false) == 0, "A zero agent speed was not treated as stopped.");
        Assert(PlayerMotion.Gait(1.9f, true, false) == 1, "Crouch was not kept.");
        Assert(PlayerMotion.Gait(7f, false, true) == 2, "Sprint was not kept.");
        Assert(PlayerMotion.Gait(3.8f, false, false) == 3, "Walk was not kept.");
        Assert(PlayerMotion.FaceTravel(1f, false), "Moving mimic did not face its travel.");
        Assert(!PlayerMotion.FaceTravel(1f, true), "Kill animation was turned away from the player.");
        Assert(!PlayerMotion.FaceTravel(0.01f, false), "A standing mimic was turned to a stale velocity.");
        Assert(PlayerMotion.FreshStare(2f) && PlayerMotion.FreshStare(5f) && !PlayerMotion.FreshStare(0.75f) && !PlayerMotion.FreshStare(7f), "A fresh stare was confused with a glance or an emote.");
        Assert(Math.Abs(PlayerMotion.Pace(11.25f, false) - 11.25f) < 0.001f, "A mimic that is still acting sped up.");
        Assert(Math.Abs(PlayerMotion.Pace(11.25f, true) - (11.25f * 1.15f)) < 0.001f, "An attacking mimic kept the player's speed.");
        Assert(Math.Abs(PlayerMotion.Pace(0f, true)) < 0.001f, "A stopped mimic was pushed into a charge.");
        Console.WriteLine("PASS: mimic gait matches player walk, crouch and sprint.");
    }
}
