using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    internal static class VoiceSync
    {
        private const string MessageName = "CEGA.Voices.v1";
        private const int MaxPacket = 4096;

        private sealed class Bag
        {
            public byte[][] Parts;
            public int Got;
            public float Started;
        }

        private static readonly Dictionary<string, Bag> bags = new Dictionary<string, Bag>();
        private static CustomMessagingManager handled;
        private static bool announced;

        internal static void Install()
        {
            VoiceLibrary.PhraseStored = SendOwnPhrase;
            VoiceLibrary.BroadcastReady = SendPlayback;
        }

        internal static void Shutdown()
        {
            VoiceLibrary.PhraseStored = null;
            VoiceLibrary.BroadcastReady = null;
            bags.Clear();
            announced = false;
            if (handled != null)
            {
                handled.UnregisterNamedMessageHandler(MessageName);
                handled = null;
            }
        }

        internal static void Tick()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || manager.CustomMessagingManager == null)
            {
                announced = false;
                return;
            }
            if (handled != manager.CustomMessagingManager)
            {
                manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, OnMessage);
                handled = manager.CustomMessagingManager;
                announced = false;
            }
            if (manager.IsServer)
                VoiceLibrary.RegisterClient(manager.LocalClientId, VoiceLibrary.LocalPeer);
            if (!manager.IsServer && !announced && VoiceLibrary.LocalPeer != null && VoiceLibrary.LocalPeer.Length > 0)
            {
                PublishShelf(manager);
                announced = true;
            }
            if (bags.Count == 0) return;
            List<string> expired = new List<string>();
            foreach (KeyValuePair<string, Bag> entry in bags)
                if (Time.unscaledTime - entry.Value.Started > 8f) expired.Add(entry.Key);
            for (int i = 0; i < expired.Count; i++) bags.Remove(expired[i]);
        }

        private static void PublishShelf(NetworkManager manager)
        {
            byte[] hello = VoiceLibrary.PackHello(VoiceLibrary.LocalPeer);
            if (hello != null) Send(manager, NetworkManager.ServerClientId, hello);
            IList<VoiceLibrary.Phrase> shelf = VoiceLibrary.Phrases;
            for (int i = 0; i < shelf.Count; i++)
            {
                if (shelf[i].PeerId != VoiceLibrary.LocalPeer) continue;
                byte[][] parts = VoiceLibrary.PackPhrase(shelf[i], 2, 0);
                if (parts == null) continue;
                for (int part = 0; part < parts.Length; part++) Send(manager, NetworkManager.ServerClientId, parts[part]);
            }
        }

        private static void SendOwnPhrase(VoiceLibrary.Phrase phrase)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (phrase == null || manager == null || !manager.IsListening || manager.IsServer) return;
            byte[][] parts = VoiceLibrary.PackPhrase(phrase, 2, 0);
            if (parts == null) return;
            for (int i = 0; i < parts.Length; i++) Send(manager, NetworkManager.ServerClientId, parts[i]);
        }

        private static void SendPlayback(byte[][] chunks)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (chunks == null || manager == null || !manager.IsListening || !manager.IsServer) return;
            IReadOnlyList<ulong> clients = manager.ConnectedClientsIds;
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i] == manager.LocalClientId) continue;
                for (int part = 0; part < chunks.Length; part++) Send(manager, clients[i], chunks[part]);
            }
        }

        private static void Send(NetworkManager manager, ulong clientId, byte[] payload)
        {
            if (payload == null || payload.Length == 0 || payload.Length > MaxPacket || manager.CustomMessagingManager == null) return;
            FastBufferWriter writer = new FastBufferWriter(payload.Length, Allocator.Temp, payload.Length);
            try
            {
                writer.WriteBytesSafe(payload, payload.Length, 0);
                manager.CustomMessagingManager.SendNamedMessage(MessageName, clientId, writer, NetworkDelivery.Reliable);
            }
            finally { writer.Dispose(); }
        }

        private static void OnMessage(ulong sender, FastBufferReader reader)
        {
            int available = reader.Length - reader.Position;
            if (available <= 0 || available > MaxPacket) return;
            byte[] payload = new byte[available];
            reader.ReadBytesSafe(ref payload, payload.Length, 0);
            VoiceLibrary.WireChunk head = VoiceLibrary.Peek(payload);
            if (!head.Ok) return;
            NetworkManager manager = NetworkManager.Singleton;
            if (head.Kind == 1)
            {
                if (manager == null || !manager.IsServer || sender == manager.LocalClientId) return;
                string peer = VoiceLibrary.ReadHello(payload);
                if (peer != null) VoiceLibrary.RegisterClient(sender, peer);
                return;
            }
            Bag bag;
            if (!bags.TryGetValue(head.Key, out bag) || bag.Parts.Length != head.Count)
            {
                bag = new Bag();
                bag.Parts = new byte[head.Count][];
                bag.Started = Time.unscaledTime;
                bags[head.Key] = bag;
            }
            if (bag.Parts[head.Index] == null) bag.Got++;
            bag.Parts[head.Index] = payload;
            if (bag.Got < bag.Parts.Length) return;
            bags.Remove(head.Key);
            VoiceLibrary.WireClip clip = VoiceLibrary.Unpack(bag.Parts);
            if (clip == null || manager == null) return;
            if (clip.Kind == 2 && manager.IsServer)
                AcceptPhrase(sender, manager, clip);
            else if (clip.Kind == 3 && !manager.IsServer)
                Play(clip);
        }

        private static void AcceptPhrase(ulong sender, NetworkManager manager, VoiceLibrary.WireClip clip)
        {
            if (sender == manager.LocalClientId) return;
            string bound = VoiceLibrary.PeerForClient(sender);
            if (bound == null)
            {
                VoiceLibrary.RegisterClient(sender, clip.PeerId);
                bound = clip.PeerId;
            }
            if (bound != clip.PeerId) return;
            VoiceLibrary.AcceptRemote(clip.Pcm, clip.Frequency, clip.PeerId, clip.CreatedUtc);
        }

        private static void Play(VoiceLibrary.WireClip clip)
        {
            MaskedPlayerEnemy[] enemies = UnityEngine.Object.FindObjectsOfType<MaskedPlayerEnemy>();
            if (enemies == null) return;
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null && enemies[i].NetworkObjectId == clip.ObjectId)
                {
                    VoiceProfile.PlayShared(enemies[i], clip.Pcm, clip.Frequency);
                    return;
                }
            }
        }
    }
}
