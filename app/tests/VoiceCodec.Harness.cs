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
            if (VoiceWire.Reject(storage) != null) return Fail("storage");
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
