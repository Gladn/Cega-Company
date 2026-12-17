using System;

namespace CEGACompany
{
    static class VoiceCodecHarness
    {
        static int Main()
        {
            if (VoiceWire.Reject(null) == null) return Fail("null");
            if (VoiceWire.Reject(new byte[32]) == null) return Fail("exact 32");
            byte[] legacy = new byte[40];
            legacy[0] = 1;
            legacy[1] = 3;
            if (VoiceWire.Reject(legacy) != "protocol_incompatible") return Fail("legacy");
            byte[] odd = new byte[25];
            odd[0] = 2;
            odd[1] = 3;
            odd[2] = 1;
            odd[3] = 2;
            if (VoiceWire.Reject(odd) != "malformed_size") return Fail("odd");
            byte[] hello = new byte[4];
            hello[0] = 1;
            hello[1] = 1;
            if (VoiceWire.Reject(hello) != null) return Fail("hello");
            byte[] storage = new byte[20];
            storage[0] = 1;
            storage[1] = 2;
            storage[2] = 1;
            if (VoiceWire.Reject(storage) != null) return Fail("storage");
            byte[] shelf = new byte[19];
            shelf[0] = 1;
            shelf[1] = 2;
            if (VoiceWire.Reject(shelf) == null) return Fail("short shelf");
            byte[] playback = new byte[33];
            playback[0] = 2;
            playback[1] = 3;
            playback[3] = 1;
            playback[32] = 1;
            if (VoiceWire.Reject(playback) == null) return Fail("short name");
            byte[] cut = new byte[32];
            cut[0] = 2;
            cut[1] = 3;
            cut[3] = 1;
            if (VoiceWire.Reject(cut) == null) return Fail("truncated v2");
            float[] samples = new float[] { 0.5f, -0.25f };
            byte[] name = System.Text.Encoding.UTF8.GetBytes("peer-ab");
            byte[] key = VoiceWire.KeyFor(3, new byte[16], 7);
            byte[] packed = VoiceWire.BuildChunk(3, 0, 1, key, 7, 42UL, name, 5L, 16000, 2, samples, 0, 2);
            float[] back;
            int op;
            ulong actor;
            int kind;
            string peer;
            long created;
            int frequency;
            string error = VoiceWire.Join(new byte[][] { packed }, out back, out op, out actor, out kind, out peer, out created, out frequency);
            if (error != null || op != 7 || actor != 42UL || Math.Abs(back[0] - 0.5f) > 0.001f) return Fail("roundtrip " + error);
            byte[] oddTail = (byte[])packed.Clone();
            Array.Resize(ref oddTail, oddTail.Length + 1);
            if (VoiceWire.Reject(oddTail) != "malformed_size") return Fail("odd first");
            if (PlaybackLedger.Accept(1, 1, 4UL, 7, 9UL, 1f) != null) return Fail("first play");
            if (PlaybackLedger.Accept(1, 1, 4UL, 7, 9UL, 1f) != "duplicate") return Fail("replay");
            if (PlaybackLedger.Accept(1, 1, 4UL, 8, 9UL, 1f) != null) return Fail("second op");
            if (PlaybackLedger.Accept(2, 1, 4UL, 8, 9UL, 1f) != "stale_generation") return Fail("stale");
            PlaybackLedger.Clear();
            for (int i = 0; i < 128; i++) if (PlaybackLedger.Accept(1, 1, 1UL, i, 1UL, 10f) != null) return Fail("fill");
            if (PlaybackLedger.Accept(1, 1, 1UL, 999, 1UL, 10f) != "ledger_full") return Fail("cap");
            if (PlaybackLedger.Accept(1, 1, 1UL, 1, 1UL, 11f) != "duplicate") return Fail("recent kept");
            PlaybackLedger.Clear();
            if (PlaybackLedger.Accept(1, 1, 4UL, 7, 9UL, 20f) != null) return Fail("reconnect");
            PlaybackLedger.Clear();
            if (VoiceWire.Negotiate(1, 2) != null || VoiceWire.Negotiate(1, 3) == null || VoiceWire.Negotiate(2, 3) != null || VoiceWire.Negotiate(0, 1) == null) return Fail("negotiate");
            byte[] legacyHello = new byte[10];
            legacyHello[0] = 1;
            legacyHello[1] = 1;
            legacyHello[2] = 7;
            if (VoiceWire.HelloVersion(legacyHello) != 1) return Fail("legacy hello");
            byte[] currentHello = new byte[11];
            currentHello[0] = 1;
            currentHello[1] = 1;
            currentHello[2] = 7;
            currentHello[10] = (byte)VoiceWire.Protocol;
            if (VoiceWire.HelloVersion(currentHello) != VoiceWire.Protocol || VoiceWire.Negotiate(VoiceWire.HelloVersion(currentHello), 3) != null) return Fail("hello version");
            PlaybackLedger.Clear();
            byte[] stamped = VoiceWire.KeyFor(3, new byte[16], 7, 1);
            byte[] stampedPacket = VoiceWire.BuildChunk(3, 0, 1, stamped, 7, 42UL, name, 5L, 16000, 2, samples, 0, 2);
            if (VoiceWire.ReadGeneration(stampedPacket) != 1) return Fail("generation");
            if (PlaybackLedger.Accept(2, VoiceWire.ReadGeneration(stampedPacket), 4UL, 7, 42UL, 3f) != "stale_generation") return Fail("stamped stale");
            byte[] lied = (byte[])packed.Clone();
            int totalAt = 33 + name.Length + 8 + 4;
            lied[totalAt] = 1;
            lied[totalAt + 1] = 0;
            lied[totalAt + 2] = 0;
            lied[totalAt + 3] = 0;
            float[] ignored;
            int ignoredOp;
            ulong ignoredActor;
            int ignoredKind;
            string ignoredPeer;
            long ignoredCreated;
            int ignoredFrequency;
            if (VoiceWire.Join(new byte[][] { lied }, out ignored, out ignoredOp, out ignoredActor, out ignoredKind, out ignoredPeer, out ignoredCreated, out ignoredFrequency) != "malformed_size") return Fail("oversize pcm");
            PlaybackLedger.Clear();
            if (PlaybackLedger.Claim(42UL, 10, 1, 2f) != null) return Fail("bind");
            if (PlaybackLedger.Claim(42UL, 11, 1, 3f) != "stale_actor") return Fail("old actor");
            if (PlaybackLedger.Claim(42UL, 11, 2, 3f) != null) return Fail("new actor");
            int previousEpoch = VoiceEpoch.Advance(0);
            int sharedEpoch = VoiceEpoch.Advance(previousEpoch);
            int hostEpoch = VoiceEpoch.Adopt(3, sharedEpoch);
            int clientEpoch = VoiceEpoch.Adopt(1, sharedEpoch);
            if (hostEpoch != sharedEpoch || clientEpoch != sharedEpoch) return Fail("epoch sync");
            byte[] liveKey = VoiceWire.KeyFor(3, new byte[16], 7, clientEpoch);
            byte[] livePacket = VoiceWire.BuildChunk(3, 0, 1, liveKey, 7, 42UL, name, 5L, 16000, 2, samples, 0, 2);
            if (VoiceEpoch.Decide(clientEpoch, VoiceWire.ReadGeneration(livePacket)) != null) return Fail("current epoch");
            if (VoiceEpoch.Decide(clientEpoch, previousEpoch) != "stale_epoch") return Fail("old round");
            byte[] epochPacket = VoiceWire.EpochPacket(sharedEpoch);
            if (VoiceWire.Reject(epochPacket) != null || VoiceWire.ReadEpoch(epochPacket) != sharedEpoch) return Fail("epoch packet");
            byte[] request = VoiceWire.EpochRequestPacket();
            if (VoiceWire.Reject(request) != null) return Fail("epoch request");
            EpochReply[] replies = new EpochReply[2];
            if (!EpochSync.AllowRequest(0) || !EpochSync.AllowReply(replies, 9UL, sharedEpoch)) return Fail("late epoch");
            if (!EpochSync.AllowReply(replies, 9UL, sharedEpoch) || EpochSync.AllowReply(replies, 9UL, sharedEpoch)) return Fail("epoch retry cap");
            EpochSync.Forget(replies, 9UL);
            if (!EpochSync.AllowReply(replies, 9UL, sharedEpoch)) return Fail("reconnect epoch");
            EpochReply[] one = new EpochReply[1];
            if (!EpochSync.AllowReply(one, 4UL, 1) || !EpochSync.AllowReply(one, 4UL, 2)) return Fail("old epoch kept the only reply slot");
            int adopted = VoiceEpoch.Adopt(1, sharedEpoch);
            if (VoiceEpoch.Decide(adopted, sharedEpoch) != null) return Fail("adopted epoch");
            Console.WriteLine("PASS");
            return 0;
        }

        static int Fail(string message)
        {
            Console.Error.WriteLine(message);
            return 1;
        }
    }
}
