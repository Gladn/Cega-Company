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
            if (queue.Count != 0 || queue.TerminalCount("failed") != 1) return Fail("failed stayed");
            VoiceTransferQueue held = new VoiceTransferQueue();
            byte[][] whole = new byte[][] { new byte[VoiceTransferQueue.MaxBytes] };
            if (!held.Admit(1, 1, 1, true, whole, 0f, out reason)) return Fail("full admit");
            if (held.Admit(1, 1, 2, true, one, 0f, out reason) || reason != "byte_budget") return Fail("reserved");
            if (held.Pump(1, 0f, delegate(VoiceTransferQueue.Item item, byte[] payload) { return true; }) != 1) return Fail("release");
            if (!held.Admit(1, 1, 3, true, one, 0f, out reason)) return Fail("after release");
            VoiceTransferQueue burst = new VoiceTransferQueue();
            for (int n = 0; n < 6; n++) if (!burst.Admit((ulong)n, 1, n, true, one, 1f, out reason)) return Fail("burst");
            int tries = burst.Pump(4, 1f, delegate(VoiceTransferQueue.Item item, byte[] payload) { return false; });
            if (tries != 4 || burst.Count != 2 || burst.TerminalCount("failed") != 4) return Fail("attempt cap");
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
