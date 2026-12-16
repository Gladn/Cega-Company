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
            public byte[][] Parts;
            public int Next;
            public string Terminal;
            public float Deadline;
        }

        readonly List<Item> items = new List<Item>();

        internal int Count { get { return items.Count; } }

        internal int PendingChunks
        {
            get
            {
                int count = 0;
                for (int i = 0; i < items.Count; i++)
                    if (items[i].Terminal == null) count += items[i].Parts.Length - items[i].Next;
                return count;
            }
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
            if (PendingBytes() + bytes > MaxBytes) { reason = "byte_budget"; return false; }
            Item item = new Item();
            item.Peer = peer;
            item.Generation = generation;
            item.Op = op;
            item.Playback = playback;
            item.Parts = parts;
            item.Deadline = now > 0f ? now + 8f : 0f;
            items.Add(item);
            return true;
        }

        internal int Pump(int budget, float now, Func<Item, byte[], bool> send)
        {
            int sent = 0;
            int index = 0;
            while (sent < budget && index < items.Count)
            {
                Item item = items[index];
                if (item.Terminal != null) { index++; continue; }
                if (item.Deadline > 0f && now > item.Deadline)
                {
                    item.Terminal = "expired";
                    index++;
                    continue;
                }
                if (item.Next >= item.Parts.Length)
                {
                    item.Terminal = "sent";
                    index++;
                    continue;
                }
                bool ok = false;
                try { ok = send(item, item.Parts[item.Next]); }
                catch (Exception) { ok = false; }
                if (!ok)
                {
                    item.Terminal = "failed";
                    index++;
                    continue;
                }
                item.Next++;
                sent++;
                if (item.Next >= item.Parts.Length) item.Terminal = "sent";
            }
            items.RemoveAll(delegate(Item item) { return item.Terminal != null; });
            return sent;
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
                items[i].Terminal = "cancelled";
                items.RemoveAt(i);
                count++;
            }
            return count;
        }

        int PendingBytes()
        {
            int bytes = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item.Terminal != null) continue;
                for (int part = item.Next; part < item.Parts.Length; part++) bytes += item.Parts[part].Length;
            }
            return bytes;
        }
    }
}
