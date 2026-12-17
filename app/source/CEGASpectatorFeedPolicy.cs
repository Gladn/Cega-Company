namespace CEGACompany
{
    // Deliberately independent of Unity so every branch can be tested without running the game.
    public enum SpectatorFeedChoice
    {
        Stock,
        Spectator,
        LivingPlayer,
        Unavailable
    }

    public static class SpectatorFeedPolicy
    {
        public static SpectatorFeedChoice Decide(bool selectedDead, bool localDead,
            bool spectatorAvailable, bool livingPlayerAvailable)
        {
            if (!selectedDead) return SpectatorFeedChoice.Stock;
            if (localDead && spectatorAvailable) return SpectatorFeedChoice.Spectator;
            if (livingPlayerAvailable) return SpectatorFeedChoice.LivingPlayer;
            return SpectatorFeedChoice.Unavailable;
        }
    }

    public static class SpectatorFeedWatchdog
    {
        public const int RebuildLimit = 1;

        public static bool ShouldRebuild(int rebuildsAlreadyUsed)
        {
            return rebuildsAlreadyUsed >= 0 && rebuildsAlreadyUsed < RebuildLimit;
        }
    }
}
