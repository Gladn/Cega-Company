using System;
using CEGACompany;

static class PlayerActHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        Assert(PlayerAct.Temper("Deceiving") == PlayerAct.Kind.Patient && PlayerAct.Temper("Cunning") == PlayerAct.Kind.Patient, "A deceiving mimic was not patient.");
        Assert(PlayerAct.Temper("Stealthy") == PlayerAct.Kind.Stealthy, "A stealthy mimic did not keep its distance.");
        Assert(PlayerAct.Temper("Aggressive") == PlayerAct.Kind.Impatient, "An aggressive mimic waited like a patient one.");
        Assert(PlayerAct.Temper(null) == PlayerAct.Kind.Patient && PlayerAct.Temper("None") == PlayerAct.Kind.Patient, "A mimic without a personality attacked on sight.");
        Assert(PlayerAct.FollowDistance(PlayerAct.Kind.Stealthy) > PlayerAct.FollowDistance(PlayerAct.Kind.Patient), "A stealthy mimic followed as close as the others.");
        Assert(PlayerAct.Grace(PlayerAct.Kind.Impatient) >= 4f && PlayerAct.Grace(PlayerAct.Kind.Patient) > PlayerAct.Grace(PlayerAct.Kind.Impatient), "The first meeting could still be an instant kill.");
        Assert(PlayerAct.Limit(PlayerAct.Kind.Patient) == 60f && PlayerAct.Limit(PlayerAct.Kind.Impatient) < PlayerAct.Limit(PlayerAct.Kind.Stealthy), "Patience did not differ between personalities.");
        Assert(!PlayerAct.Release(PlayerAct.Kind.Impatient, 2f, false, 5f), "An aggressive mimic attacked during the first pause.");
        Assert(!PlayerAct.Release(PlayerAct.Kind.Patient, 70f, true, 0f), "A watched mimic attacked.");
        Assert(PlayerAct.Release(PlayerAct.Kind.Impatient, 6f, false, 1.2f), "An aggressive mimic kept the act after the player looked away.");
        Assert(!PlayerAct.Release(PlayerAct.Kind.Patient, 12f, false, 2f), "A patient mimic attacked before its pause.");
        Assert(PlayerAct.Release(PlayerAct.Kind.Patient, 12f, false, 2.5f), "A patient mimic never attacked once unseen.");
        Assert(PlayerAct.Release(PlayerAct.Kind.Patient, 61f, false, 1.2f), "A minute together did not end on the next look-away.");
        Assert(!PlayerAct.Release(PlayerAct.Kind.Impatient, 20f, true, 5f), "A watched mimic ended the act at the impatience limit.");
        Assert(PlayerAct.Limit(PlayerAct.Kind.Impatient) == 8f, "The impatient threshold changed.");
        Assert(PlayerAct.Noticed(0f, 0f, 12f, false, true), "A visible player in range was ignored.");
        Assert(PlayerAct.Noticed(0f, 4f, 12f, false, true), "A visible player on a nearby floor was ignored.");
        Assert(!PlayerAct.Noticed(0f, 4f, 12f, true, true), "A player behind a wall started the act.");
        Assert(!PlayerAct.Noticed(0f, 30f, 12f, false, true), "A player on a distant floor started the act.");
        Assert(!PlayerAct.Noticed(0f, 0f, 12f, false, false), "A dead player started the act.");
        Assert(PlayerAct.Looking(0.6f, 10f, false) && !PlayerAct.Looking(0.2f, 10f, false), "Looking at the mimic was not detected.");
        Assert(!PlayerAct.Looking(0.9f, 10f, true) && !PlayerAct.Looking(0.9f, 20f, false), "A corner or a distant glance still counted as being watched.");
        Assert(PlayerAct.Charge(PlayerAct.Kind.Impatient, true, true), "An aggressive mimic kept the player's speed after committing.");
        Assert(!PlayerAct.Charge(PlayerAct.Kind.Impatient, false, true), "An aggressive mimic sped up while still acting.");
        Assert(!PlayerAct.Charge(PlayerAct.Kind.Patient, true, true) && !PlayerAct.Charge(PlayerAct.Kind.Stealthy, true, true), "A patient mimic charged with the aggressive one.");
        Assert(!PlayerAct.Charge(PlayerAct.Kind.Impatient, true, false), "A charge continued without a living target.");
        Console.WriteLine("PASS: mimics hold the act while watched and break it by patience.");
    }
}
