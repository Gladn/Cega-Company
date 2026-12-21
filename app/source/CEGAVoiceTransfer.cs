using System;
using System.Collections.Generic;

namespace CEGACompany
{
    internal sealed class VoiceTransferQueue
    {
        internal const int MaxChunks = 256;
        internal const int MaxBytes = 256 * 4096;

        internal sealed class Item
        {
            public ulong Peer;
            public int Generation;
            public int Op;
            public bool Playback;
            public int Epoch;
            public byte[][] Parts;
            public int Next;
            public string Terminal;
            public float Deadline;
        }

        readonly List<Item> items = new List<Item>();
        readonly List<string> terminals = new List<string>();
        internal int DroppedTerminals;
        const int MaxTerminals = 64;

        internal int Count { get { return items.Count; } }

        internal int PendingChunks
        {
            get
            {
                int count = 0;
                for (int i = 0; i < items.Count; i++)
                    if (items[i].Terminal == null) count += items[i].Parts.Length;
                return count;
            }
        }

        internal bool Admit(ulong peer, int generation, int op, bool playback, int epoch, byte[][] parts, float now, out string reason)
        {
            bool accepted = Admit(peer, generation, op, playback, parts, now, out reason);
            if (accepted && items.Count > 0) items[items.Count - 1].Epoch = epoch;
            return accepted;
        }

        internal int CancelPlaybackEpoch(int epoch)
        {
            return Cancel(delegate(Item item) { return item.Playback && item.Epoch != epoch; });
        }

        internal bool Admit(ulong peer, int generation, int op, bool playback, byte[][] parts, float now, out string reason)
        {
            reason = null;
            if (parts == null || parts.Length == 0) { reason = "empty"; return false; }
            int bytes = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null || parts[i].Length == 0) { reason = "empty"; return false; }
                bytes += parts[i].Length;
            }
            if (PendingChunks + parts.Length > MaxChunks) { reason = "queue_full"; return false; }
            if (ReservedBytes() + bytes > MaxBytes) { reason = "byte_budget"; return false; }
            Item item = new Item();
            item.Peer = peer;
            item.Generation = generation;
            item.Op = op;
            item.Playback = playback;
            item.Parts = parts;
            item.Deadline = now + 8f;
            items.Add(item);
            return true;
        }

        internal int Pump(int budget, float now, Func<Item, byte[], bool> send)
        {
            int attempts = 0;
            bool wantPlayback = true;
            while (attempts < budget)
            {
                int index = Pick(wantPlayback);
                if (index < 0) break;
                Item item = items[index];
                wantPlayback = !item.Playback;
                if (item.Terminal != null) { index++; continue; }
                if (now > item.Deadline)
                {
                    Finish(item, "expired");
                    index++;
                    continue;
                }
                if (item.Next >= item.Parts.Length)
                {
                    Finish(item, "sent");
                    index++;
                    continue;
                }
                bool ok = false;
                try { ok = send(item, item.Parts[item.Next]); }
                catch (Exception) { ok = false; }
                attempts++;
                if (!ok)
                {
                    Finish(item, "failed");
                    index++;
                    continue;
                }
                item.Next++;
                if (item.Next >= item.Parts.Length) Finish(item, "sent");
            }
            items.RemoveAll(delegate(Item item) { return item.Terminal != null; });
            return attempts;
        }

        int Pick(bool playback)
        {
            int fallback = -1;
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item.Terminal != null) continue;
                if (item.Playback == playback) return i;
                if (fallback < 0) fallback = i;
            }
            return fallback;
        }

        internal int CancelPeer(ulong peer)
        {
            return Cancel(delegate(Item item) { return item.Peer == peer; });
        }

        internal int CancelGeneration(int generation)
        {
            return Cancel(delegate(Item item) { return item.Generation != generation; });
        }

        internal int CancelAll()
        {
            return Cancel(delegate(Item item) { return true; });
        }

        int Cancel(Predicate<Item> match)
        {
            int count = 0;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (items[i].Terminal != null || !match(items[i])) continue;
                Finish(items[i], "cancelled");
                items.RemoveAt(i);
                count++;
            }
            return count;
        }

        internal string[] TakeTerminals()
        {
            string[] copy = terminals.ToArray();
            terminals.Clear();
            return copy;
        }

        internal int TerminalCount(string outcome)
        {
            int count = 0;
            for (int i = 0; i < terminals.Count; i++) if (terminals[i].StartsWith(outcome + " ", StringComparison.Ordinal)) count++;
            return count;
        }

        void Finish(Item item, string outcome)
        {
            item.Terminal = outcome;
            if (terminals.Count >= MaxTerminals)
            {
                terminals.RemoveAt(0);
                DroppedTerminals++;
            }
            terminals.Add(outcome + " " + item.Op.ToString() + " " + item.Peer.ToString() + " " + item.Generation.ToString() + " " + item.Next.ToString() + " " + (item.Playback ? "1" : "0"));
        }

        internal static class ShelfCursor
        {
            internal const int MaxTries = 4;

            internal static int Advance(int cursor, int count, bool admitted, int tries)
            {
                if (count < 0) count = 0;
                if (cursor < 0 || cursor >= count) return -1;
                if (admitted || tries + 1 >= MaxTries)
                {
                    int next = cursor + 1;
                    return next >= count ? -1 : next;
                }
                return cursor;
            }
        }

        int ReservedBytes()
        {
            int bytes = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item.Terminal != null) continue;
                for (int part = 0; part < item.Parts.Length; part++) bytes += item.Parts[part].Length;
            }
            return bytes;
        }
    }
}
