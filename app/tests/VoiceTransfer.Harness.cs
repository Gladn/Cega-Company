using System;

namespace CEGACompany
{
    static class VoiceTransferHarness
    {
        static int Main()
        {
            VoiceTransferQueue queue = new VoiceTransferQueue();
            byte[][] one = new byte[][] { new byte[] { 1, 2, 3, 4 } };
            byte[][] many = new byte[256][];
            for (int i = 0; i < many.Length; i++) many[i] = new byte[100];
            string reason;
            if (!queue.Admit(1, 1, 7, true, one, 10f, out reason)) return Fail("admit");
            if (queue.Admit(2, 1, 8, true, many, 10f, out reason)) return Fail("over admit");
            if (reason != "queue_full") return Fail("reason " + reason);
            int sent = queue.Pump(4, 10f, delegate(VoiceTransferQueue.Item item, byte[] payload) { return item.Op == 7; });
            if (sent != 1 || queue.PendingChunks != 0) return Fail("pump");
            if (!queue.Admit(3, 2, 9, true, one, 10f, out reason)) return Fail("second");
            if (!queue.Admit(4, 2, 10, false, one, 10f, out reason)) return Fail("shelf");
            if (queue.CancelPeer(3) != 1) return Fail("cancel peer");
            if (queue.PendingChunks != 1) return Fail("peer left");
            if (queue.CancelAll() != 1 || queue.PendingChunks != 0) return Fail("cancel all");
            if (!queue.Admit(5, 3, 11, true, one, 10f, out reason)) return Fail("retry");
            sent = queue.Pump(4, 10f, delegate(VoiceTransferQueue.Item item, byte[] payload) { return false; });
            if (sent != 0 || queue.Count != 0) return Fail("failed stayed");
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
