using System;
using CEGACompany;

static class ChristmasHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        Assert(!ChristmasCalendar.InSeason(11, 30), "30 November was treated as the season.");
        Assert(ChristmasCalendar.InSeason(12, 1) && ChristmasCalendar.InSeason(12, 14) && ChristmasCalendar.InSeason(12, 31), "December was outside the season.");
        Assert(ChristmasCalendar.InSeason(1, 1) && ChristmasCalendar.InSeason(1, 6), "The season ended before 6 January.");
        Assert(!ChristmasCalendar.InSeason(1, 7) && !ChristmasCalendar.InSeason(7, 25), "The season stayed on after 6 January.");
        Assert(ChristmasCalendar.ModeActive("On", 7, 25) && !ChristmasCalendar.ModeActive("Off", 12, 25), "Manual On or Off followed the calendar.");
        Assert(ChristmasCalendar.ModeActive("Auto", 12, 14) && !ChristmasCalendar.ModeActive("Auto", 1, 7), "Auto did not follow 1 December through 6 January.");
        Assert(!ChristmasCalendar.ModeActive("maybe", 11, 30) && ChristmasCalendar.ModeActive("maybe", 12, 1), "An unknown mode did not fall back to the calendar.");

        ChristmasChoice on = ChristmasCalendar.Choose("Auto", true, true, true, true, 12, 14);
        Assert(on.ChristmasMode() == "On" && on.ShowSnow() && on.FallingSnow() == "Light" && on.EntranceLights() && on.ExtraDecor(), "An active season did not turn the decorations on.");
        Assert(on.SnowfallWeight(12) == 40 && on.BlizzardWeight(5) == 15 && on.DropshipSnowyChance() == 1f, "Seasonal weather or the snowy dropship did not turn on.");
        Assert(on.SnowfallWeight(20) == 40 && on.BlizzardWeight(9) == 15, "A custom baseline was ignored while the boost was on.");

        ChristmasChoice quiet = ChristmasCalendar.Choose("Auto", false, false, false, false, 12, 14);
        Assert(quiet.Active && !quiet.ShowSnow() && quiet.FallingSnow() == "Off" && !quiet.EntranceLights() && quiet.SnowfallWeight(12) == 12 && quiet.BlizzardWeight(5) == 5 && quiet.DropshipSnowyChance() == 0f, "The individual switches did not stay off inside the season.");

        ChristmasChoice off = ChristmasCalendar.Choose("Off", true, true, true, true, 12, 25);
        Assert(!off.Active && off.SnowfallWeight(20) == 20 && off.BlizzardWeight(9) == 9 && off.DropshipSnowyChance() == 0f && off.ChristmasMode() == "Off", "Turning the season off did not restore the previous weights.");
        Assert(ChristmasCalendar.NeedsFlakeSuppress("  ") && !ChristmasCalendar.NeedsFlakeSuppress("Snowfall,Blizzard,Eclipsed"), "A player's flake exception list would be replaced.");

        ChristmasLatch latch = new ChristmasLatch();
        latch.Begin("Auto", true, true, true, true, 12, 14);
        Assert(latch.Set && !latch.Applied, "Choosing the season marked it applied.");
        latch.Begin("Auto", true, true, true, true, 1, 7);
        Assert(latch.Choice.Active, "The lobby recalculated the season after midnight.");
        latch.End();
        latch.Begin("Auto", true, true, true, true, 1, 7);
        Assert(!latch.Choice.Active, "A new lobby kept the previous season.");
        ChristmasChoice round = ChristmasCalendar.Unpack(ChristmasCalendar.Pack(on));
        Assert(round.Active && round.Decorations && round.DecorativeSnow && round.WeatherBoost && round.HolidayDropship, "The lobby message dropped a switch.");
        ChristmasChoice empty = ChristmasCalendar.Unpack(ChristmasCalendar.Pack(off));
        Assert(!empty.Active && empty.Decorations && empty.DecorativeSnow, "The lobby message turned the switches off with the season.");
        Console.WriteLine("PASS: Christmas follows the host calendar and restores the previous weather weights.");
    }
}
