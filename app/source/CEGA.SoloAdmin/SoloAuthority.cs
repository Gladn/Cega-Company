using GameNetcodeStuff;
using Unity.Netcode;

namespace Cega.SoloAdmin
{
    internal static class SoloAuthority
    {
        internal static PlayerControllerB LocalPlayer
        {
            get { return StartOfRound.Instance == null ? null : StartOfRound.Instance.localPlayerController; }
        }

        internal static bool Allowed
        {
            get
            {
                NetworkManager network = NetworkManager.Singleton;
                PlayerControllerB player = LocalPlayer;
                if (network == null || !network.IsListening || !network.IsHost || network.ConnectedClientsIds == null)
                    return false;
                var ids = network.ConnectedClientsIds;
                bool localConnected = ids.Count == 1 && ids[0] == network.LocalClientId;
                bool living = player != null && player.IsOwner && player.isPlayerControlled && !player.isPlayerDead;
                return SoloPolicy.Allows(network.IsListening, network.IsHost, ids.Count, localConnected, living);
            }
        }

        internal static bool CanAffect(PlayerControllerB player)
        {
            return player != null && player == LocalPlayer && Allowed;
        }
    }
}
