using System;
using CEGACompany;

static class PlayerActHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        Assert(!PlayerAct.Pretend(4, 9, 0), "A zero chance still pretended.");
        Assert(PlayerAct.Pretend(4, 9, 100), "A certain chance attacked immediately.");
        Assert(PlayerAct.Pretend(4, 9, 65) == PlayerAct.Pretend(4, 9, 65), "The same mimic changed whether it pretends.");
        float longer = PlayerAct.Seconds(4, 9, true);
        float shorter = PlayerAct.Seconds(4, 9, false);
        Assert(longer >= 20f && longer <= 45f, "A pretending mimic did not keep the act for 20 to 45 seconds.");
        Assert(shorter >= 6f && shorter <= 10f, "A mimic that does not pretend still attacked immediately.");
        Assert(longer > shorter, "Pretending was not the longer act.");
        Console.WriteLine("PASS: mimics hesitate and sometimes pretend to be a player.");
    }
}
