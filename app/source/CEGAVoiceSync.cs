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
            public int Generation;
        }

        private static readonly Dictionary<string, Bag> bags = new Dictionary<string, Bag>();
        private static readonly VoiceTransferQueue outbound = new VoiceTransferQueue();
        private static int lobbyGeneration;
        private static CustomMessagingManager handled;
        private static NetworkManager boundManager;
        private static int buffered;
        private static bool announced;
        private static int shelfCursor;
        private static int shelfTries;
        private static float shelfRetryAt;
        private static bool roundKnown;
        private static bool roundLanded;
        private static int epochPublished = -1;
        private static int epochAsks;
        private static readonly EpochReply[] epochReplies = new EpochReply[16];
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
            shelfCursor = 0;
            shelfTries = 0;
            shelfRetryAt = 0f;
        }

        internal static void Tick()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || manager.CustomMessagingManager == null)
            {
                if (boundManager != null || handled != null) Detach();
                announced = false;
                shelfCursor = 0;
                shelfTries = 0;
                shelfRetryAt = 0f;
                bags.Clear();
                PlaybackLedger.Clear();
                buffered = 0;
                outbound.CancelAll();
                Drain();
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
                manager.OnClientConnectedCallback += OnClientJoined;
                boundManager = manager;
                announced = false;
                shelfCursor = 0;
                shelfTries = 0;
                shelfRetryAt = 0f;
                outbound.CancelAll();
                PlaybackLedger.Clear();
                roundKnown = false;
                epochPublished = -1;
                epochAsks = 0;
                if (manager.IsServer) VoiceLibrary.NoteEpoch(VoiceEpoch.Advance(VoiceLibrary.SharedEpoch));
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
                outbound.CancelAll();
                bags.Clear();
                buffered = 0;
                PlaybackLedger.Clear();
                announced = false;
                shelfCursor = 0;
                shelfTries = 0;
                shelfRetryAt = 0f;
                epochAsks = 0;
            }
            if (manager.IsServer)
            {
                VoiceLibrary.RegisterClient(manager.LocalClientId, VoiceLibrary.LocalPeer);
                if (VoiceLibrary.SharedEpoch == 0) VoiceLibrary.NoteEpoch(VoiceEpoch.Advance(0));
                StartOfRound round = StartOfRound.Instance;
                bool landed = round != null && round.shipHasLanded;
                if (!roundKnown)
                {
                    roundKnown = true;
                    roundLanded = landed;
                }
                else if (landed != roundLanded)
                {
                    roundLanded = landed;
                    VoiceLibrary.NoteEpoch(VoiceEpoch.Advance(VoiceLibrary.SharedEpoch));
                    outbound.CancelPlaybackEpoch(VoiceLibrary.SharedEpoch);
                    PlaybackLedger.Clear();
                    bags.Clear();
                    buffered = 0;
                }
                if (epochPublished != VoiceLibrary.SharedEpoch)
                {
                    PublishEpoch(manager);
                    epochPublished = VoiceLibrary.SharedEpoch;
                }
            }
            if (!manager.IsServer && handled != null && EpochSync.AllowRequest(epochAsks) && (epochAsks == 0 || VoiceLibrary.SharedEpoch == 0))
            {
                if (Send(manager, NetworkManager.ServerClientId, VoiceWire.EpochRequestPacket())) epochAsks++;
            }
            if (!manager.IsServer && !announced && VoiceLibrary.LocalPeer != null && VoiceLibrary.LocalPeer.Length > 0 && Time.unscaledTime >= shelfRetryAt)
            {
                int before = shelfCursor;
                int next = PublishShelf(manager, shelfCursor);
                if (next < 0)
                {
                    announced = true;
                    shelfTries = 0;
                }
                else if (next != before)
                {
                    shelfCursor = next;
                    shelfTries = 0;
                    shelfRetryAt = 0f;
                }
                else
                {
                    int advanced = VoiceTransferQueue.ShelfCursor.Advance(before, before + 1, false, shelfTries);
                    shelfTries++;
                    if (advanced != before)
                    {
                        shelfCursor = advanced < 0 ? before + 1 : advanced;
                        shelfTries = 0;
                        shelfRetryAt = 0f;
                    }
                    else shelfRetryAt = Time.unscaledTime + 2f;
                }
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
                boundManager.OnClientConnectedCallback -= OnClientJoined;
                boundManager = null;
            }
            if (handled != null)
            {
                try { handled.UnregisterNamedMessageHandler(MessageName); }
                catch (Exception) { }
                handled = null;
            }
            outbound.CancelAll();
            Drain();
            PlaybackLedger.Clear();
            lobbyGeneration++;
            epochAsks = 0;
        }

        private static void OnClientJoined(ulong clientId)
        {
            NetworkManager manager = boundManager;
            if (manager == null || !manager.IsServer || clientId == manager.LocalClientId || VoiceLibrary.SharedEpoch <= 0) return;
            EpochSync.Forget(epochReplies, clientId);
            Send(manager, clientId, VoiceWire.EpochPacket(VoiceLibrary.SharedEpoch));
        }

        private static void PublishEpoch(NetworkManager manager)
        {
            byte[] packet = VoiceWire.EpochPacket(VoiceLibrary.SharedEpoch);
            IReadOnlyList<ulong> clients = manager.ConnectedClientsIds;
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i] == manager.LocalClientId) continue;
                Send(manager, clients[i], packet);
            }
        }

        private static void OnClientLeft(ulong clientId)
        {
            VoiceLibrary.ForgetClient(clientId);
            EpochSync.Forget(epochReplies, clientId);
            DropSender(clientId);
            outbound.CancelPeer(clientId);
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

        private static int PublishShelf(NetworkManager manager, int start)
        {
            if (start <= 0)
            {
                byte[] hello = VoiceLibrary.PackHello(VoiceLibrary.LocalPeer);
                if (hello != null) Send(manager, NetworkManager.ServerClientId, hello);
            }
            IList<VoiceLibrary.Phrase> shelf = VoiceLibrary.Phrases;
            if (start < 0) start = 0;
            for (int i = start; i < shelf.Count; i++)
            {
                if (shelf[i].PeerId != VoiceLibrary.LocalPeer) continue;
                byte[][] parts = VoiceLibrary.PackPhrase(shelf[i], 2, 0);
                if (parts == null) continue;
                string ignored;
                if (!outbound.Admit(NetworkManager.ServerClientId, lobbyGeneration, 0, false, parts, Time.unscaledTime, out ignored))
                {
                    NoteVoice("Voice.TransferRejected", ignored ?? "queue_full", 0);
                    return i;
                }
            }
            return -1;
        }

        private static void SendOwnPhrase(VoiceLibrary.Phrase phrase)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (phrase == null || manager == null || !manager.IsListening || manager.IsServer) return;
            byte[][] parts = VoiceLibrary.PackPhrase(phrase, 2, 0);
            if (parts == null) return;
            string ignored;
            if (!outbound.Admit(NetworkManager.ServerClientId, lobbyGeneration, 0, false, parts, Time.unscaledTime, out ignored))
                NoteVoice("Voice.TransferRejected", ignored ?? "queue_full", 0);
        }

        private static void SendPlayback(byte[][] chunks)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (chunks == null || manager == null || !manager.IsListening || !manager.IsServer) return;
            IReadOnlyList<ulong> clients = manager.ConnectedClientsIds;
            if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
            VoiceLibrary.WireClip playback = VoiceLibrary.Unpack(chunks);
            if (playback == null || playback.Kind != 3 || playback.Generation != VoiceLibrary.SharedEpoch) return;
            int op = playback.PlaybackOp;
            int peers = 0;
            int admitted = 0;
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i] == manager.LocalClientId) continue;
                peers++;
                int remote = VoiceLibrary.ProtocolOf(clients[i]);
                string negotiated = remote == 0 ? null : VoiceWire.Negotiate(remote, 3);
                if (negotiated != null)
                {
                    log.LogInfo("CEGA outcome: Voice.TransferRejected op=voice-" + op.ToString() + " stage=failed reason=" + negotiated);
                    continue;
                }
                string reason;
                if (!outbound.Admit(clients[i], lobbyGeneration, op, true, playback.Generation, chunks, Time.unscaledTime, out reason))
                {
                    log.LogInfo("CEGA outcome: Voice.TransferRejected op=voice-" + op.ToString() + " stage=failed reason=" + (reason ?? "queue_full"));
                    continue;
                }
                admitted++;
            }
            if (admitted > 0) log.LogInfo("CEGA outcome: Mimic.VoiceQueued op=voice-" + op.ToString() + " stage=queued peers=" + admitted.ToString() + " chunks=" + chunks.Length.ToString());
        }

        private static void Pump(NetworkManager manager)
        {
            outbound.Pump(4, Time.unscaledTime, delegate(VoiceTransferQueue.Item item, byte[] payload)
            {
                return Send(manager, item.Peer, payload);
            });
            Drain();
        }

        static void Drain()
        {
            string[] done = outbound.TakeTerminals();
            for (int n = 0; n < done.Length; n++)
            {
                string[] part = done[n].Split(' ');
                int doneOp = 0;
                if (part.Length > 1) int.TryParse(part[1], out doneOp);
                string peer = part.Length > 2 ? part[2] : "0";
                bool playback = part.Length > 5 && part[5] == "1";
                string doneName = part[0] == "sent" && playback ? "Mimic.VoiceSent" : part[0] == "sent" ? "Voice.TransferCompleted" : part[0] == "failed" ? "Voice.TransferFailed" : part[0] == "expired" ? "Voice.TransferExpired" : "Voice.TransferCancelled";
                if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
                log.LogInfo("CEGA outcome: " + doneName + " op=voice-" + doneOp.ToString() + " stage=" + part[0] + " peers=" + peer);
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
            if (payload.Length >= 2 && payload[1] == 5)
            {
                NetworkManager current = NetworkManager.Singleton;
                if (current != null && current.IsServer && VoiceWire.Reject(payload) == null && EpochSync.AllowReply(epochReplies, sender, VoiceLibrary.SharedEpoch))
                    Send(current, sender, VoiceWire.EpochPacket(VoiceLibrary.SharedEpoch));
                return;
            }
            if (payload.Length >= 2 && payload[1] == 4)
            {
                if (sender != NetworkManager.ServerClientId) return;
                if (VoiceWire.Reject(payload) != null) return;
                int announcedEpoch = VoiceWire.ReadEpoch(payload);
                VoiceLibrary.NoteEpoch(VoiceEpoch.Adopt(VoiceLibrary.LobbyGeneration, announcedEpoch));
                return;
            }
            VoiceLibrary.WireChunk head = VoiceLibrary.Peek(payload);
            if (!head.Ok) return;
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null) return;
            if (!VoiceLibrary.VoiceAdmission.DirectionAllows(head.Kind, manager.IsServer, sender == NetworkManager.ServerClientId, sender == manager.LocalClientId)) return;
            if (head.Kind == 1)
            {
                string peer = VoiceLibrary.ReadHello(payload);
                if (peer != null && VoiceWire.Negotiate(VoiceLibrary.ReadHelloVersion(payload), 1) == null)
                {
                    VoiceLibrary.RegisterClient(sender, peer);
                    VoiceLibrary.NoteProtocol(sender, VoiceLibrary.ReadHelloVersion(payload));
                }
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
                bag.Generation = VoiceLibrary.SharedEpoch;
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
                int packetGeneration = clip.Generation;
                int currentEpoch = VoiceLibrary.SharedEpoch;
                string epochReason = VoiceEpoch.Decide(currentEpoch, packetGeneration);
                if (epochReason != null)
                {
                    if (log == null) log = BepInEx.Logging.Logger.CreateLogSource("CEGA Mimic Balance");
                    log.LogInfo("CEGA outcome: Mimic.VoiceRejected op=voice-" + clip.PlaybackOp.ToString() + " stage=failed reason=" + epochReason + " packetEpoch=" + packetGeneration.ToString() + " currentEpoch=" + currentEpoch.ToString());
                    return;
                }
                string replay = PlaybackLedger.Accept(currentEpoch, packetGeneration, sender, clip.PlaybackOp, clip.ObjectId, Time.unscaledTime);
                if (replay != null)
                {
                    NoteVoice(replay == "duplicate" ? "Voice.DuplicateRejected" : "Mimic.VoiceRejected", replay, clip.PlaybackOp);
                    return;
                }
                NoteVoice("Mimic.VoiceReceived", "validated", clip.PlaybackOp);
                Play(clip, bag.Started);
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

        private static void Play(VoiceLibrary.WireClip clip, float started)
        {
            playingOp = clip == null ? 0 : clip.PlaybackOp;
            MaskedPlayerEnemy known;
                if (knownEnemies.TryGetValue(clip.ObjectId, out known) && known != null)
            {
                string claim = PlaybackLedger.Claim(clip.ObjectId, known.GetInstanceID(), clip.Generation, Time.unscaledTime);
                if (claim != null) { NoteVoice("Mimic.VoiceRejected", claim, playingOp); return; }
                NotePlay(VoiceProfile.PlayShared(known, clip.Pcm, clip.Frequency));
                return;
            }
            MaskedPlayerEnemy[] enemies = UnityEngine.Object.FindObjectsOfType<MaskedPlayerEnemy>();
            if (enemies == null)
            {
                NoteVoice("Mimic.VoiceRejected", "object_not_ready", playingOp);
                return;
            }
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] == null) continue;
                knownEnemies[enemies[i].NetworkObjectId] = enemies[i];
                if (enemies[i].NetworkObjectId == clip.ObjectId)
                {
                    string claim = PlaybackLedger.Claim(clip.ObjectId, enemies[i].GetInstanceID(), clip.Generation, Time.unscaledTime);
                    if (claim != null) { NoteVoice("Mimic.VoiceRejected", claim, playingOp); return; }
                    NotePlay(VoiceProfile.PlayShared(enemies[i], clip.Pcm, clip.Frequency));
                    return;
                }
            }
            NoteVoice("Mimic.VoiceRejected", "object_not_ready", playingOp);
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
