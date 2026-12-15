using System;
using CEGACompany;

static class BaboonHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    static float Near(float value, float expected)
    {
        return Math.Abs(value - expected);
    }

    public static void Main()
    {
        Assert(BaboonFearMath.Target(1f, 0f, 1, 0.45f, 20f) == 1f, "One baboon at a full shout did not panic-level.");
        Assert(Near(BaboonFearMath.Target(1f, 0f, 2, 0.45f, 20f), 1f / 1.45f) < 0.001f, "Two baboons did not retreat-level.");
        Assert(Near(BaboonFearMath.Target(1f, 0f, 4, 0.45f, 20f), 1f / 2.35f) < 0.001f, "Four baboons left the hesitation band.");
        Assert(BaboonFearMath.Target(1f, 0f, 10, 0.45f, 20f) < 0.22f, "Ten baboons were intimidated by a shout alone.");
        Assert(BaboonFearMath.Target(1f, 20f, 1, 0.45f, 20f) == 0f, "A shout at the edge still raised fear.");
        float quiet = BaboonFearMath.Target(0.3f, 0f, 1, 0.45f, 20f);
        Assert(quiet < 0.22f, "A quiet voice scared a lone baboon.");
        float example = BaboonFearMath.Target(0.85f, 3f, 2, 0.45f, 20f);
        Assert(Near(example, 0.528f) < 0.01f, "The worked example was not about 0.528.");
        Assert(BaboonFearMath.Target(0.9f, 3f, 2, 0.45f, 20f) >= example, "A louder shout lowered fear.");
        Assert(BaboonFearMath.Target(1f, 0f, 5, 0.45f, 20f) <= BaboonFearMath.Target(1f, 0f, 4, 0.45f, 20f), "A larger pack made the shout stronger.");
        Assert(BaboonFearMath.Target(float.NaN, 1f, 1, 0.45f, 20f) == 0f, "NaN entered the fear state.");

        BaboonFear fear = new BaboonFear();
        BaboonFearMath.Advance(ref fear, 1f, 0.2f, 2f, 0.15f, 3f);
        Assert(fear.Mood == BaboonMood.Hesitation || fear.Mood == BaboonMood.Retreat, "Fear jumped to panic on the first tick.");
        BaboonFearMath.Advance(ref fear, 1f, 0.2f, 2f, 0.15f, 3f);
        Assert(fear.Level >= 0.75f && fear.Mood == BaboonMood.Panic, "A sustained shout never reached panic.");
        float held = fear.Level;
        BaboonFearMath.Advance(ref fear, 0f, 1f, 2f, 0.15f, 3f);
        Assert(fear.Level == held, "Fear dropped before the memory window.");
        BaboonFearMath.Advance(ref fear, 0f, 2.1f, 2f, 0.15f, 3f);
        Assert(fear.Level < held, "Fear never decayed after the memory window.");
        BaboonMood edge = BaboonFearMath.MoodFor(BaboonMood.Retreat, 0.40f);
        Assert(edge == BaboonMood.Retreat, "Fear flickered out of retreat at the exit threshold.");
        Assert(BaboonFearMath.MoodFor(BaboonMood.Retreat, 0.34f) == BaboonMood.Hesitation, "Retreat did not ease into hesitation.");
        Console.WriteLine("PASS: baboon fear follows shout loudness, distance, and pack size.");
    }
}
