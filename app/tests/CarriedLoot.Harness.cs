using System;
using CEGACompany;

static class CarriedLootHarness
{
    static void Assert(bool condition, string why) { if (!condition) throw new Exception(why); }

    public static void Main()
    {
        Assert(!CarriedLoot.Carry(17, 3, 0), "A zero chance still put loot in a mimic's hands.");
        Assert(CarriedLoot.Carry(17, 3, 100), "A certain chance left the mimic empty-handed.");
        Assert(CarriedLoot.Carry(17, 3, 60) == CarriedLoot.Carry(17, 3, 60), "The same mimic changed its mind about carrying loot.");
        Assert(CarriedLoot.Choose(17, 3, 4) == CarriedLoot.Choose(17, 3, 4), "The same mimic changed the item it carries.");
        Assert(CarriedLoot.Choose(17, 3, 0) == -1, "An empty vanilla list still produced an item.");
        Assert(CarriedLoot.Eligible(true, false, false, "Gold bar"), "Gold bar was rejected as vanilla loot.");
        Assert(!CarriedLoot.Eligible(true, true, false, "Gold bar"), "A two-handed item was put in one hand.");
        Assert(!CarriedLoot.Eligible(false, false, false, "Flashlight"), "A tool was treated as scrap.");
        Assert(!CarriedLoot.Eligible(true, false, false, "Shotgun"), "A shotgun was treated as carried loot.");
        Assert(!CarriedLoot.Eligible(true, false, false, "Landmine"), "A landmine was put in a mimic's hands.");
        Assert(!CarriedLoot.Eligible(true, false, false, "Jetpack"), "A jetpack was put in a mimic's hands.");
        Assert(!CarriedLoot.Eligible(true, false, false, "Modded trophy"), "A mod item was treated as vanilla scrap.");
        int shown = CarriedLoot.DisplayValue(40, 80, 9, 2);
        Assert(shown >= 40 && shown <= 80, "The carried price left the item's vanilla range.");
        Assert(CarriedLoot.DropValue(80) == 12, "Dropped loot was not capped at 12.");
        Assert(CarriedLoot.DropValue(8) == 2, "A cheap item was not reduced to a quarter of its minimum.");
        Assert(CarriedLoot.DropValue(0) == 1, "A zero-value drop disappeared.");
        Assert(CarriedLoot.DelayedScrapValue(1, 1, 80) == 80, "The carried price was not sent while the item was still held.");
        Assert(CarriedLoot.DelayedScrapValue(1, 2, 12) == -1, "A delayed sync sent the old price after the loot was dropped.");
        CarriedLoot.DropStep mismatch = CarriedLoot.Advance(true, false, false, false, false, 12, 3);
        Assert(mismatch.PriceFailed && mismatch.Reason == "price_mismatch" && !mismatch.DoSpawn && mismatch.DoFall && !mismatch.DoSync, "A price mismatch spawned again or skipped the fall.");
        CarriedLoot.DropStep repeat = CarriedLoot.Advance(true, false, true, true, false, 12, 3);
        Assert(!repeat.DoSpawn && !repeat.DoPrice && !repeat.DoFall && !repeat.DoSync, "A second update duplicated the drop or sent the wrong price.");
        Console.WriteLine("PASS: mimics can appear holding cheap vanilla loot.");
    }
}
