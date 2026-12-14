using System;
using CEGACompany;

static class CrewLookHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        bool[] crew = { false, true, true, true };
        int first = CrewLook.Choose(17, 1, crew);
        int second = CrewLook.Choose(17, 2, crew);
        int third = CrewLook.Choose(17, 3, crew);
        Assert(first == CrewLook.Choose(17, 1, crew), "The same crew and seed changed the copied player.");
        Assert(first >= 1 && first <= 3 && second >= 1 && second <= 3 && third >= 1 && third <= 3, "A natural mimic copied an empty slot.");
        Assert(CrewLook.Choose(17, 1, new[] { false, false }) == -1, "A lobby without players invented a suit.");
        bool distinct = first != second || second != third || first != third;
        Assert(distinct, "Different mimics always copied the same player.");
        Console.WriteLine("PASS: natural mimics copy a connected player's look.");
    }
}
