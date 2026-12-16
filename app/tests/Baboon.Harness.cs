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
        Assert(BaboonFearMath.Movement(false, true, true, true, true, true, false) == "no_voice", "Silence looked like a route failure.");
        Assert(BaboonFearMath.Movement(true, true, false, true, true, true, false) == "below_threshold", "A quiet decision looked like a stuck agent.");
        Assert(BaboonFearMath.Movement(true, true, true, true, false, false, false) == "off_mesh", "An off-mesh agent looked like a rejected path.");
        Assert(BaboonFearMath.Movement(true, true, true, true, true, true, false) == "no_movement", "An accepted path looked like movement.");
        Assert(BaboonFearMath.PathRead(true, 0, false) == "path_pending", "A pending path looked finished.");
        Assert(BaboonFearMath.PathRead(false, 2, false) == "path_invalid", "An invalid path looked pending.");
        Assert(BaboonFearMath.PathRead(false, 0, false) == "no_progress", "A complete path without motion looked like movement.");
        Assert(BaboonFearMath.PathRead(false, 0, true) == "moved", "Movement was rejected.");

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

        float near = BaboonFearMath.Target(0.8f, 3f, 1, 0.45f, 20f);
        float far = BaboonFearMath.Target(1f, 19f, 1, 0.45f, 20f);
        float[] pair = { far, near };
        Assert(Near(near, 0.699f) < 0.01f && BaboonFearMath.Best(pair, 2, -1) == 1, "A distant shout beat a close one.");
        Assert(Near(BaboonFearMath.Target(1f, 0f, 3, 0.45f, 20f), 0.526f) < 0.001f, "Three baboons left the table.");
        Assert(Near(BaboonFearMath.Target(1f, 0f, 6, 0.45f, 20f), 0.308f) < 0.001f, "Six baboons left the table.");
        Assert(Near(BaboonFearMath.Target(1f, 0f, 8, 0.45f, 20f), 0.241f) < 0.001f, "Eight baboons left the table.");
        Assert(BaboonFearMath.Target(1f, 21f, 1, 0.45f, 20f) == 0f, "Past the reach still raised fear.");
        Assert(BaboonFearMath.Normalize(0.2f, 0.5f, 1f) == 0f, "Noise below the floor remained.");
        Assert(BaboonFearMath.Smooth(0.2f, 0.9f, 0.2f) == 0.9f, "A short shout was smoothed away.");

        BaboonFear memory = new BaboonFear();
        memory.Level = 0.8f;
        memory.Mood = BaboonMood.Panic;
        BaboonFearMath.Advance(ref memory, 0f, 3f, 2f, 0.15f, 3f);
        Assert(memory.Level == 0.8f, "Fear decayed inside the memory window.");
        BaboonFearMath.Advance(ref memory, 0f, 1f, 2f, 0.15f, 3f);
        Assert(Near(memory.Level, 0.65f) < 0.001f, "The crossing tick decayed the whole second.");

        BaboonPace pace = new BaboonPace();
        float speed = 5f;
        for (int i = 0; i < 10; i++) speed = pace.Next(speed, true);
        Assert(Near(speed, 3.5f) < 0.001f, "Hesitation slowed the same speed again.");
        speed = pace.Next(6f, true);
        Assert(Near(speed, 4.2f) < 0.001f, "A new vanilla speed was not scaled once.");
        speed = pace.Next(speed, false);
        Assert(Near(speed, 6f) < 0.001f, "Leaving hesitation did not restore the latest speed.");

        Assert(BaboonFearMath.Due(1f, 2f, 0f, true), "Entering retreat waited for the route timer.");
        Assert(!BaboonFearMath.Due(1f, 2f, 1f, false), "A tiny goal shift requested another path.");
        Assert(!BaboonFearMath.Due(1f, 2f, 4f, false), "A two metre shift ignored the route cooldown.");
        Assert(BaboonFearMath.PathRead(false, 1, true) == "path_partial", "A partial path counted as retreat.");
        Assert(BaboonFearMath.Step(10f) == 1f && BaboonFearMath.Step(0.25f) == 0.25f, "A long pause was integrated in full.");

        BaboonVoiceTuning broken = BaboonVoiceTuning.Stock();
        broken.Bands.PanicEnter = 0.1f;
        bool replaced;
        BaboonVoiceTuning safe = BaboonFearMath.Sanitize(broken, out replaced);
        Assert(replaced && safe.Bands.PanicEnter == BaboonFearMath.PanicEnter, "A broken threshold was applied.");
        BaboonVoiceTuning old = BaboonVoiceTuning.Stock();
        safe = BaboonFearMath.Sanitize(old, out replaced);
        Assert(!replaced && safe.MaxDistance == 20f, "The original four settings were rejected.");
        Console.WriteLine("PASS: baboon fear follows shout loudness, distance, and pack size.");
    }
}
