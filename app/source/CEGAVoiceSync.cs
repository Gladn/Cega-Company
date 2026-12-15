using System;
using System.Collections.Generic;
using BepInEx.Logging;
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
            public ulong Sender;
            public byte[][] Parts;
            public int Got;
            public int Bytes;
            public float Started;
        }

        private static readonly Dictionary<string, Bag> bags = new Dictionary<string, Bag>();
        private static readonly Queue<byte[]> outbound = new Queue<byte[]>();
        private static readonly Queue<ulong> outboundClient = new Queue<ulong>();
        private static readonly Queue<TransferMark> outboundMark = new Queue<TransferMark>();
        private sealed class TransferMark { public int Left; public int Op; public bool Playback; }
        private static CustomMessagingManager handled;
        private static NetworkManager boundManager;
        private static int buffered;
        private static bool announced;
        private static int voiceSyncOp;
        private static ManualLogSource log;

        internal static void Install()
        {
            VoiceLibrary.PhraseStored = SendOwnPhrase;
            VoiceLibrary.BroadcastReady = SendPlayback;
        }

        internal static void Shutdown()
        {
            VoiceLibrary.PhraseStored = null;
            VoiceLibrary.BroadcastReady = null;
            Detach();
            bags.Clear();
            buffered = 0;
            VoiceLibrary.EndConnection();
            announced = false;
        }

        internal static void Tick()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || manager.CustomMessagingManager == null)
            {
                announced = false;
                bags.Clear();
                buffered = 0;
                outbound.Clear();
                outboundClient.Clear();
                VoiceLibrary.EndConnection();
                return;
            }
            if (!ReferenceEquals(boundManager, manager))
            {
                Detach();
                bags.Clear();
                buffered = 0;
                VoiceLibrary.BeginLobby();
                VoiceLibrary.EndConnection();
                knownEnemies.Clear();
                manager.OnClientDisconnectCallback += OnClientLeft;
                boundManager = manager;
                announced = false;
            }
            if (handled != manager.CustomMessagingManager)
            {
                if (handled != null)
                {
                    try { handled.UnregisterNamedMessageHandler(MessageName); }
                    catch (Exception) { }
                }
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
            Pump(manager);
            if (bags.Count == 0) return;
            List<string> expired = new List<string>();
            foreach (KeyValuePair<string, Bag> entry in bags)
                if (Time.unscaledTime - entry.Value.Started > 8f) expired.Add(entry.Key);
            for (int i = 0; i < expired.Count; i++)
            {
                Bag stale;
                if (bags.TryGetValue(expired[i], out stale)) RemoveBag(expired[i], stale);
            }
        }

        private static void Detach()
        {
            if (boundManager != null)
            {
                boundManager.OnClientDisconnectCallback -= OnClientLeft;
                boundManager = null;
            }
            if (handled != null)
            {
                try { handled.UnregisterNamedMessageHandler(MessageName); }
                catch (Exception) { }
                handled = null;
            }
        }

        private static void OnClientLeft(ulong clientId)
        {
            VoiceLibrary.ForgetClient(clientId);
            DropSender(clientId);
        }

        private static void RemoveBag(string key, Bag bag)
        {
            if (bag != null) buffered -= bag.Bytes;
            if (buffered < 0) buffered = 0;
            bags.Remove(key);
        }

        private static int BagsFrom(ulong sender)
        {
            int count = 0;
            foreach (KeyValuePair<string, Bag> entry in bags)
                if (entry.Value.Sender == sender) count++;
            return count;
        }

        private static void DropSender(ulong sender)
        {
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, Bag> entry in bags)
                if (entry.Value.Sender == sender) keys.Add(entry.Key);
            for (int i = 0; i < keys.Count; i++)
            {
                Bag bag;
                if (bags.TryGetValue(keys[i], out bag)) RemoveBag(keys[i], bag);
            }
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
                Admit(NetworkManager.ServerClientId, parts, 0, false);
            }
        }

        private static void SendOwnPhrase(VoiceLibrary.Phrase phrase)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (phrase == null || manager == null || !manager.IsListening || manager.IsServer) return;
            byte[][] parts = VoiceLibrary.PackPhrase(phrase, 2, 0);
            if (parts == null) return;
            Admit(NetworkManager.ServerClientId, parts, 0, false);
        }

        private static void SendPlayback(byte[][] chunks)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (chunks == null || manager == null || !manager.IsListening || !manager.IsServer) return;
            IReadOnlyList<ulong> clients = manager.ConnectedClientsIds;
            if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
            int op = VoiceProfile.CurrentPlaybackOp;
            int peers = 0;
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i] == manager.LocalClientId) continue;
                peers++;
                if (!Admit(clients[i], chunks, op, true))
                    log.LogInfo("CEGA outcome: Voice.TransferRejected op=voice-" + op.ToString() + " stage=failed reason=queue_full peers=" + peers.ToString());
            }
            if (peers > 0) log.LogInfo("CEGA outcome: Mimic.VoiceQueued op=voice-" + op.ToString() + " stage=queued peers=" + peers.ToString() + " chunks=" + chunks.Length.ToString());
        }

        private static bool Admit(ulong clientId, byte[][] parts, int op, bool playback)
        {
            if (parts == null || parts.Length == 0) return false;
            if (outbound.Count + parts.Length > 256) return false;
            TransferMark mark = new TransferMark();
            mark.Left = parts.Length;
            mark.Op = op;
            mark.Playback = playback;
            for (int i = 0; i < parts.Length; i++)
            {
                outbound.Enqueue(parts[i]);
                outboundClient.Enqueue(clientId);
                outboundMark.Enqueue(mark);
            }
            return true;
        }

        private static void Enqueue(ulong clientId, byte[] payload)
        {
            if (payload == null || outbound.Count >= 256)
            {
                if (payload != null) NoteVoice("Voice.TransferRejected", "queue_full");
                return;
            }
            TransferMark mark = new TransferMark();
            mark.Left = 1;
            outbound.Enqueue(payload);
            outboundClient.Enqueue(clientId);
            outboundMark.Enqueue(mark);
        }

        private static void Pump(NetworkManager manager)
        {
            int sent = 0;
            while (sent < 4 && outbound.Count > 0 && outboundClient.Count > 0 && outboundMark.Count > 0)
            {
                TransferMark mark = outboundMark.Dequeue();
                if (Send(manager, outboundClient.Dequeue(), outbound.Dequeue())) mark.Left--;
                if (mark.Playback && mark.Left == 0)
                    NoteVoice("Mimic.VoiceSent", "sent", mark.Op);
                sent++;
            }
        }

        private static bool Send(NetworkManager manager, ulong clientId, byte[] payload)
        {
            if (payload == null || payload.Length == 0 || payload.Length > MaxPacket || manager.CustomMessagingManager == null) return false;
            FastBufferWriter writer = new FastBufferWriter(payload.Length, Allocator.Temp, payload.Length);
            try
            {
                writer.WriteBytesSafe(payload, payload.Length, 0);
                manager.CustomMessagingManager.SendNamedMessage(MessageName, clientId, writer, NetworkDelivery.Reliable);
            }
            finally { writer.Dispose(); }
            return true;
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
            if (manager == null) return;
            if (!VoiceLibrary.VoiceAdmission.DirectionAllows(head.Kind, manager.IsServer, sender == NetworkManager.ServerClientId, sender == manager.LocalClientId)) return;
            if (head.Kind == 1)
            {
                string peer = VoiceLibrary.ReadHello(payload);
                if (peer != null) VoiceLibrary.RegisterClient(sender, peer);
                return;
            }
            string key = VoiceLibrary.VoiceAdmission.BagKey(VoiceLibrary.LobbyGeneration, sender, head.Kind, head.Key);
            Bag bag;
            bool exists = bags.TryGetValue(key, out bag);
            bool slotFilled = exists && head.Index >= 0 && head.Index < bag.Parts.Length && bag.Parts[head.Index] != null;
            bool sameBytes = slotFilled && VoiceLibrary.VoiceAdmission.SameChunk(bag.Parts[head.Index], payload);
            VoiceLibrary.VoiceAdmission.BagDecision decision = VoiceLibrary.VoiceAdmission.DecideBag(exists, exists ? bag.Parts.Length : 0, head.Count, slotFilled, sameBytes, bags.Count, BagsFrom(sender), buffered, payload.Length);
            if (decision == VoiceLibrary.VoiceAdmission.BagDecision.DropConflict)
            {
                if (exists) RemoveBag(key, bag);
                return;
            }
            if (decision == VoiceLibrary.VoiceAdmission.BagDecision.IgnoreDuplicate || decision == VoiceLibrary.VoiceAdmission.BagDecision.Reject) return;
            if (!exists)
            {
                bag = new Bag();
                bag.Sender = sender;
                bag.Parts = new byte[head.Count][];
                bag.Started = Time.unscaledTime;
                bags[key] = bag;
            }
            if (head.Index < 0 || head.Index >= bag.Parts.Length) return;
            bag.Parts[head.Index] = payload;
            bag.Got++;
            bag.Bytes += payload.Length;
            buffered += payload.Length;
            if (bag.Got < bag.Parts.Length) return;
            RemoveBag(key, bag);
            VoiceLibrary.WireClip clip = VoiceLibrary.Unpack(bag.Parts);
            if (clip == null) return;
            if (clip.Kind == 2 && manager.IsServer)
                AcceptPhrase(sender, manager, clip);
            else if (clip.Kind == 3 && !manager.IsServer)
            {
                NoteVoice("Mimic.VoiceReceived", "validated", clip.PlaybackOp);
                Play(clip);
            }
        }

        private static void AcceptPhrase(ulong sender, NetworkManager manager, VoiceLibrary.WireClip clip)
        {
            if (sender == manager.LocalClientId) return;
            string bound = VoiceLibrary.PeerForClient(sender);
            if (bound == null)
            {
                if (!VoiceLibrary.RegisterClient(sender, clip.PeerId)) return;
                bound = clip.PeerId;
            }
            if (bound != clip.PeerId) return;
            VoiceLibrary.AcceptRemote(clip.Pcm, clip.Frequency, clip.PeerId, clip.CreatedUtc);
        }

        static readonly Dictionary<ulong, MaskedPlayerEnemy> knownEnemies = new Dictionary<ulong, MaskedPlayerEnemy>();

        private static void Play(VoiceLibrary.WireClip clip)
        {
            playingOp = clip == null ? 0 : clip.PlaybackOp;
            MaskedPlayerEnemy known;
            if (knownEnemies.TryGetValue(clip.ObjectId, out known) && known != null)
            {
                NotePlay(VoiceProfile.PlayShared(known, clip.Pcm, clip.Frequency));
                return;
            }
            MaskedPlayerEnemy[] enemies = UnityEngine.Object.FindObjectsOfType<MaskedPlayerEnemy>();
            if (enemies == null) return;
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] == null) continue;
                knownEnemies[enemies[i].NetworkObjectId] = enemies[i];
                if (enemies[i].NetworkObjectId == clip.ObjectId)
                {
                    NotePlay(VoiceProfile.PlayShared(enemies[i], clip.Pcm, clip.Frequency));
                    return;
                }
            }
            NoteVoice("Mimic.VoiceRejected", "object_not_ready");
        }

        static int playingOp;
        static void NotePlay(string reason)
        {
            if (reason == null) NoteVoice("Mimic.VoicePlayStarted", "started", playingOp);
            else NoteVoice("Mimic.VoiceRejected", reason, playingOp);
        }

        static void NoteVoice(string type, string stage)
        {
            NoteVoice(type, stage, voiceSyncOp);
        }

        static void NoteVoice(string type, string stage, int op)
        {
            if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
            string tail = type == "Mimic.VoiceRejected" || type == "Voice.TransferRejected" ? " stage=failed reason=" + stage : " stage=" + stage;
            log.LogInfo("CEGA outcome: " + type + " op=voice-" + op.ToString() + tail);
        }
    }
}
