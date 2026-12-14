using System;
using System.Collections.Generic;
using CEGACompany;

static class PlayerEmoteHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        List<int> used = new List<int>();
        PlayerEmote.Remember(used, 4);
        PlayerEmote.Remember(used, 4);
        PlayerEmote.Remember(used, -1);
        PlayerEmote.Remember(used, 9);
        Assert(used.Count == 2 && used[0] == 4 && used[1] == 9, "A used emote was stored twice or a missing emote was stored.");
        Assert(PlayerEmote.Pick(4, used.ToArray(), 0) == 4, "A mimic dropped an emote a player had already used.");
        Assert(PlayerEmote.Pick(2, used.ToArray(), 1) == 9, "A mimic used an emote nobody had played.");
        Assert(PlayerEmote.Pick(2, new int[0], 0) == -1, "A mimic emoted before anyone else did.");
        Console.WriteLine("PASS: mimics repeat only emotes players have used.");
    }
}
