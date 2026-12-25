namespace Cega.SoloAdmin
{
    // Kept independent of Unity so the authority boundary can be tested without the game.
    public static class SoloPolicy
    {
        public static bool Allows(bool listening, bool host, int connectedCount, bool localIsConnected,
                                  bool hasLivingLocalPlayer)
        {
            return listening && host && connectedCount == 1 && localIsConnected && hasLivingLocalPlayer;
        }
    }
}
