using System;

static class BodyCamSpectatorHarness
{
    static int checks;
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }

    static void Main()
    {
        Check(CEGACompany.SpectatorFeedWatchdog.ShouldRebuild(0), "The first stalled feed may be rebuilt once.");
        Check(!CEGACompany.SpectatorFeedWatchdog.ShouldRebuild(1), "A second stall must keep the existing feed.");
        Check(!CEGACompany.SpectatorFeedWatchdog.ShouldRebuild(8), "Repeated stalls must not allocate another feed.");
        Check(!CEGACompany.SpectatorFeedWatchdog.ShouldRebuild(-1), "A negative rebuild count must not allocate.");
        Console.WriteLine("PASS: " + checks + " independent feed watchdog scenarios.");
    }
}
