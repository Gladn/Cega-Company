using System;

// Crew selection and wire tests never create engine audio objects.
namespace UnityEngine
{
    public class Object
    {
        public static void Destroy(Object value) { throw new NotSupportedException(); }
    }
    public enum AudioClipLoadType { DecompressOnLoad }
    public enum AudioDataLoadState { Loaded }
    public class AudioClip : Object
    {
        public int channels { get; private set; }
        public int frequency { get; private set; }
        public int samples { get; private set; }
        public AudioClipLoadType loadType { get; private set; }
        public AudioDataLoadState loadState { get; private set; }
        public static AudioClip Create(string name, int length, int channels, int frequency, bool stream) { throw new NotSupportedException(); }
        public bool GetData(float[] data, int offset) { throw new NotSupportedException(); }
        public bool SetData(float[] data, int offset) { throw new NotSupportedException(); }
    }
}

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
            VoiceTransferQueue fans = new VoiceTransferQueue();
            for (ulong peer = 1; peer <= 3; peer++) if (!fans.Admit(peer, 4, 7, true, one, 1f, out reason)) return Fail("fan");
            fans.Pump(4, 1f, delegate(VoiceTransferQueue.Item item, byte[] payload) { return item.Peer != 2UL; });
            if (fans.TerminalCount("sent") != 2 || fans.TerminalCount("failed") != 1) return Fail("fan result");
            string[] records = fans.TakeTerminals();
            bool sawPeer = false;
            for (int i = 0; i < records.Length; i++) if (records[i].StartsWith("failed 7 2 ")) sawPeer = true;
            if (!sawPeer) return Fail("peer terminal");
            if (!fans.Admit(9, 4, 7, true, one, 1f, out reason) || fans.CancelAll() != 1) return Fail("shutdown");
            string[] end = fans.TakeTerminals();
            if (end.Length != 1 || !end[0].StartsWith("cancelled ", StringComparison.Ordinal)) return Fail("shutdown drain");
            if (fans.TakeTerminals().Length != 0) return Fail("second shutdown");
            VoiceTransferQueue flood = new VoiceTransferQueue();
            for (int n = 0; n < 70; n++) flood.Admit((ulong)(n + 1), 1, n, true, one, 1f, out reason);
            flood.Pump(70, 1f, delegate(VoiceTransferQueue.Item item, byte[] payload) { return false; });
            if (flood.TerminalCount("failed") > 64 || flood.DroppedTerminals == 0) return Fail("terminal cap");
            VoiceTransferQueue urgent = new VoiceTransferQueue();
            byte[][] shelfPart = { new byte[1] };
            byte[][] speechPart = { new byte[1] };
            if (!urgent.Admit(1, 1, 1, false, shelfPart, 0f, out reason) || !urgent.Admit(1, 1, 2, true, speechPart, 0f, out reason)) return Fail("priority admit");
            int first = -1;
            urgent.Pump(1, 0f, delegate(VoiceTransferQueue.Item item, byte[] payload) { first = item.Op; return true; });
            if (first != 2) return Fail("shelf blocked speech");
            VoiceTransferQueue epochs = new VoiceTransferQueue();
            byte[][] part = { new byte[] { 1 } };
            if (!epochs.Admit(1, 4, 1, false, 0, part, 0f, out reason)) return Fail("shelf epoch");
            if (!epochs.Admit(1, 4, 2, true, 1, part, 0f, out reason)) return Fail("old playback");
            if (!epochs.Admit(1, 4, 3, true, 2, part, 0f, out reason)) return Fail("current playback");
            if (epochs.CancelPlaybackEpoch(2) != 1) return Fail("round change cancelled the wrong playback");
            int mask = 0;
            int sentOps = 0;
            epochs.Pump(4, 0f, delegate(VoiceTransferQueue.Item item, byte[] payload) { mask |= 1 << item.Op; sentOps++; return true; });
            if (sentOps != 2 || (mask & 2) == 0 || (mask & 4) != 0 || (mask & 8) == 0) return Fail("round change ate the shelf or the current phrase");
            if (epochs.Admit(1, 9, 4, false, 0, part, 1f, out reason) && epochs.CancelGeneration(4) != 1) return Fail("a new lobby kept the old shelf");
            if (VoiceTransferQueue.ShelfCursor.Advance(0, 3, false, 0) != 0) return Fail("shelf retried");
            if (VoiceTransferQueue.ShelfCursor.Advance(0, 3, false, 3) != 1) return Fail("shelf gave up");
            if (VoiceTransferQueue.ShelfCursor.Advance(2, 3, true, 0) != -1) return Fail("shelf finished");
            if (!CrewPlayback()) return Fail("crew recordings were lost or one speaker dominated playback");
            Console.WriteLine("PASS");
            return 0;
        }

        static bool CrewPlayback()
        {
            const string host = "peer-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
            const string guest = "peer-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
            VoiceLibrary.Open(true, false, false, 30, null, guest);
            try
            {
                long now = DateTime.UtcNow.Ticks;
                if (VoiceLibrary.Capture(Recording(0.16), 16000, guest, now) != 1) return false;
                byte[][] shelf = VoiceLibrary.PackPhrase(VoiceLibrary.ChooseForDonor(guest), 2, 0);
                VoiceLibrary.WireClip upload = VoiceLibrary.Unpack(shelf);
                if (shelf[0].Length <= 1296 || upload == null || upload.PeerId != guest) return false;
                VoiceLibrary.Open(true, false, false, 30, null, host);
                VoiceLibrary.BeginLobby();
                if (!VoiceLibrary.RegisterClient(0, host) || !VoiceLibrary.RegisterClient(1, guest)) return false;
                if (VoiceLibrary.Capture(Recording(0.08), 16000, host, now) != 1) return false;
                if (VoiceLibrary.AcceptRemote(upload.Pcm, upload.Frequency, upload.PeerId, upload.CreatedUtc) != 1) return false;
                VoiceLibrary.Phrase guestPhrase = VoiceLibrary.ChooseForDonor(guest);
                var first = VoiceLibrary.ChooseForCrew();
                var second = VoiceLibrary.ChooseForCrew();
                if (first == null || second == null || first.PeerId == second.PeerId) return false;
                var playback = VoiceLibrary.Unpack(VoiceLibrary.PackPhrase(guestPhrase, 3, 123, 7, 1));
                if (playback == null || playback.PeerId != guest || playback.ObjectId != 123 || playback.PlaybackOp != 7) return false;
                float[] echo; int rate;
                if (!VoiceLibrary.CrewEcho(1, true, out echo, out rate) || echo == null || rate < 8000 ||
                    VoiceLibrary.CrewEcho(0, true, out echo, out rate)) return false;
                var tagged = VoiceLibrary.ForPlayback(guestPhrase, 0);
                if (tagged.PeerId != "peer-slot-1" || guestPhrase.PeerId != guest) return false;
                var shared = VoiceLibrary.Unpack(VoiceLibrary.PackPhrase(tagged, 3, 123, 8, 1));
                VoiceLibrary.RememberCrewEcho(shared, 0);
                if (!VoiceLibrary.CrewEcho(1, false, out echo, out rate) ||
                    VoiceLibrary.CrewEcho(0, false, out echo, out rate)) return false;
                VoiceLibrary.ForgetClient(1);
                if (VoiceLibrary.CrewEcho(1, false, out echo, out rate)) return false;
                return VoiceLibrary.ChooseForCrew().PeerId == host && VoiceLibrary.ChooseForDonor(guest).PeerId == guest;
            }
            finally { VoiceLibrary.Close(); }
        }

        static float[] Recording(double rate)
        {
            var pcm = new float[32000];
            for (int i = 0; i < pcm.Length; i++) pcm[i] = (float)(Math.Sin(i * rate) * 0.5);
            return pcm;
        }

        static int Fail(string message)
        {
            Console.Error.WriteLine(message);
            return 1;
        }
    }
}
