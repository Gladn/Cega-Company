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
        Check(CEGACompany.SpectatorFeedPolicy.Decide(false, false, false, false) ==
            CEGACompany.SpectatorFeedChoice.Stock, "Alive target must use original OpenBodyCams.");
        Check(CEGACompany.SpectatorFeedPolicy.Decide(false, true, true, true) ==
            CEGACompany.SpectatorFeedChoice.Stock, "A living radar target must not be hijacked on local death.");
        Check(CEGACompany.SpectatorFeedPolicy.Decide(true, true, true, false) ==
            CEGACompany.SpectatorFeedChoice.Spectator, "Solo death must follow spectator camera.");
        Check(CEGACompany.SpectatorFeedPolicy.Decide(true, true, true, true) ==
            CEGACompany.SpectatorFeedChoice.Spectator, "Dead local player must follow spectate selection.");
        Check(CEGACompany.SpectatorFeedPolicy.Decide(true, false, false, true) ==
            CEGACompany.SpectatorFeedChoice.LivingPlayer, "A dead teammate must fall back to living crew.");
        Check(CEGACompany.SpectatorFeedPolicy.Decide(true, true, false, true) ==
            CEGACompany.SpectatorFeedChoice.LivingPlayer, "No spectator camera must use a living target.");
        Check(CEGACompany.SpectatorFeedPolicy.Decide(true, true, false, false) ==
            CEGACompany.SpectatorFeedChoice.Unavailable, "No viable camera must not be marked healthy.");
        Console.WriteLine("PASS: " + checks + " spectator camera routing scenarios.");
    }
}
