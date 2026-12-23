using System;
using CEGACompany;

internal static class FacilityConnectionsHarness
{
    private static void Equal(float expected, float actual)
    {
        if (Math.Abs(expected - actual) > 0.00001f)
            throw new Exception("Expected " + expected + ", got " + actual);
    }

    private static void Main()
    {
        Equal(0.5f, DoorwayChancePolicy.IncreaseConnections(0f));
        Equal(0.75f, DoorwayChancePolicy.IncreaseConnections(0.5f));
        Equal(1f, DoorwayChancePolicy.IncreaseConnections(1f));
        Equal(-1f, DoorwayChancePolicy.IncreaseConnections(-1f));
        Equal(2f, DoorwayChancePolicy.IncreaseConnections(2f));
        if (!float.IsNaN(DoorwayChancePolicy.IncreaseConnections(float.NaN))) throw new Exception("NaN changed");
        Console.WriteLine("PASS: eligible closed doorway probability is halved.");
    }
}