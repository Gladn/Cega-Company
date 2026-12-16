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
