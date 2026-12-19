using System;

namespace CEGACompany
{
    internal static class VoiceWire
    {
        internal const int Protocol = 2;

        internal static int HelloVersion(byte[] packet)
        {
            if (packet == null || packet.Length < 4 || packet[0] != 1 || packet[1] != 1) return 0;
            int length = packet[2];
            if (length <= 0 || length > 80) return 0;
            if (packet.Length == 3 + length) return 1;
            if (packet.Length != 4 + length) return 0;
            return packet[3 + length];
        }

        internal static string Negotiate(int remote, int kind)
        {
            if (remote < 1 || remote > Protocol) return "protocol_incompatible";
            if (kind < 1 || kind > 5) return "protocol_incompatible";
            if (kind == 3 && remote < Protocol) return "protocol_incompatible";
            return null;
        }

        internal static byte[] KeyFor(int kind, byte[] phraseKey, int operationId)
        {
            return KeyFor(kind, phraseKey, operationId, 0);
        }

        internal static byte[] KeyFor(int kind, byte[] phraseKey, int operationId, int generation)
        {
            if (kind != 3) return phraseKey;
            byte[] key = new byte[16];
            key[0] = (byte)(operationId & 255);
            key[1] = (byte)((operationId >> 8) & 255);
            key[2] = (byte)((operationId >> 16) & 255);
            key[3] = (byte)((operationId >> 24) & 255);
            key[4] = (byte)(generation & 255);
            key[5] = (byte)((generation >> 8) & 255);
            key[6] = (byte)((generation >> 16) & 255);
            key[7] = (byte)((generation >> 24) & 255);
            return key;
        }

        internal static int ReadGeneration(byte[] packet)
        {
            if (packet == null || packet.Length < 12 || packet[1] != 3) return 0;
            return ReadInt(packet, 8);
        }

        internal static byte[] EpochPacket(int epoch)
        {
            byte[] packet = new byte[8];
            packet[0] = 1;
            packet[1] = 4;
            packet[4] = (byte)(epoch & 255);
            packet[5] = (byte)((epoch >> 8) & 255);
            packet[6] = (byte)((epoch >> 16) & 255);
            packet[7] = (byte)((epoch >> 24) & 255);
            return packet;
        }

        internal static byte[] EpochRequestPacket()
        {
            byte[] packet = new byte[4];
            packet[0] = 1;
            packet[1] = 5;
            return packet;
        }

        internal static int ReadEpoch(byte[] packet)
        {
            if (packet == null || packet.Length < 8 || packet[1] != 4) return 0;
            return ReadInt(packet, 4);
        }

        internal static int HeaderBytes(int kind, bool first, int nameLength)
        {
            int size = kind == 3 ? 24 : 20;
            if (!first) return size;
            if (kind == 3) size += 8;
            return size + 1 + nameLength + 16;
        }

        internal static void WriteCommon(byte[] packet, int kind, int index, int count, byte[] key, int operationId)
        {
            packet[0] = (byte)(kind == 3 ? 2 : 1);
            packet[1] = (byte)kind;
            packet[2] = (byte)index;
            packet[3] = (byte)count;
            if (key != null && key.Length >= 16) Array.Copy(key, 0, packet, 4, 16);
            if (kind != 3) return;
            packet[20] = (byte)(operationId & 255);
            packet[21] = (byte)((operationId >> 8) & 255);
            packet[22] = (byte)((operationId >> 16) & 255);
            packet[23] = (byte)((operationId >> 24) & 255);
        }

        internal static bool Compatible(byte[] packet)
        {
            if (packet == null || packet.Length < 4) return false;
            if (packet[0] == 1 && packet[1] == 3) return false;
            if (packet[1] == 3) return packet[0] == 2 && packet.Length >= 24;
            return packet[0] == 1;
        }

        internal static int ReadOp(byte[] packet)
        {
            return (packet[20] & 255) | ((packet[21] & 255) << 8) | ((packet[22] & 255) << 16) | ((packet[23] & 255) << 24);
        }

        internal static string Reject(byte[] packet)
        {
            if (packet == null || packet.Length < 4) return "malformed_header";
            int kind = packet[1];
            if (packet[0] == 1 && kind == 3) return "protocol_incompatible";
            if (kind == 1) return packet[0] == 1 ? null : "protocol_incompatible";
            if (kind == 4) return packet[0] == 1 && packet.Length >= 8 ? null : "malformed_header";
            if (kind == 5) return packet[0] == 1 && packet.Length >= 4 ? null : "malformed_header";
            if (kind == 2)
            {
                if (packet[0] != 1 || packet.Length < 20) return "malformed_header";
                if (packet[2] != 0) return PcmTail(packet, 20);
                return FirstMeta(packet, 20);
            }
            if (kind != 3 || packet[0] != 2 || packet.Length < 24) return "malformed_header";
            if (packet[2] != 0) return PcmTail(packet, 24);
            if (packet.Length < 33) return "malformed_header";
            int nameLength = packet[32];
            if (nameLength <= 0 || nameLength > 80) return "malformed_header";
            int pcm = 33 + nameLength + 16;
            if (pcm > packet.Length) return "malformed_header";
            return PcmTail(packet, pcm);
        }

        static string FirstMeta(byte[] packet, int nameAt)
        {
            if (packet.Length <= nameAt) return "malformed_header";
            int nameLength = packet[nameAt];
            if (nameLength <= 0 || nameLength > 80) return "malformed_header";
            int pcm = nameAt + 1 + nameLength + 16;
            if (pcm > packet.Length) return "malformed_header";
            return PcmTail(packet, pcm);
        }

        static int SampleCount(byte[] packet, int cursor)
        {
            if (packet == null || cursor < 0 || cursor > packet.Length) return -1;
            int bytes = packet.Length - cursor;
            if ((bytes & 1) != 0) return -1;
            return bytes / 2;
        }

        static string PcmTail(byte[] packet, int pcm)
        {
            int bytes = packet.Length - pcm;
            if (bytes < 0) return "malformed_header";
            if ((bytes & 1) != 0) return "malformed_size";
            return null;
        }

        internal static byte[] BuildChunk(int kind, int index, int count, byte[] key, int operationId, ulong objectId, byte[] name, long created, int frequency, int totalSamples, float[] pcm, int offset, int take)
        {
            if (pcm == null || take < 0 || offset < 0 || offset + take > pcm.Length) return null;
            if ((kind != 2 && kind != 3) || count <= 0 || index < 0 || index >= count) return null;
            int header = HeaderBytes(kind, index == 0, index == 0 && name != null ? name.Length : 0);
            if (index == 0 && (name == null || name.Length == 0 || name.Length > 80)) return null;
            byte[] packet = new byte[header + take * 2];
            WriteCommon(packet, kind, index, count, key, operationId);
            int cursor = kind == 3 ? 24 : 20;
            if (index == 0)
            {
                if (kind == 3)
                {
                    WriteULong(packet, cursor, objectId);
                    cursor += 8;
                }
                packet[cursor] = (byte)name.Length;
                cursor++;
                Array.Copy(name, 0, packet, cursor, name.Length);
                cursor += name.Length;
                WriteULong(packet, cursor, unchecked((ulong)created));
                cursor += 8;
                WriteInt(packet, cursor, frequency);
                cursor += 4;
                WriteInt(packet, cursor, totalSamples);
                cursor += 4;
            }
            for (int sample = 0; sample < take; sample++)
            {
                float value = pcm[offset + sample];
                if (value > 1f) value = 1f;
                if (value < -1f) value = -1f;
                short encoded = (short)Math.Round(value * 32767d);
                packet[cursor] = (byte)(encoded & 255);
                packet[cursor + 1] = (byte)((encoded >> 8) & 255);
                cursor += 2;
            }
            return packet;
        }

        internal static string Join(byte[][] chunks, out float[] pcm, out int operationId, out ulong actor, out int kind, out string peer, out long created, out int frequency)
        {
            pcm = null;
            operationId = 0;
            actor = 0;
            kind = 0;
            peer = null;
            created = 0;
            frequency = 0;
            if (chunks == null || chunks.Length == 0 || chunks[0] == null) return "malformed_header";
            string first = Reject(chunks[0]);
            if (first != null) return first;
            if (chunks[0][2] != 0 || chunks[0][3] != chunks.Length) return "malformed_header";
            kind = chunks[0][1];
            if (kind == 3) operationId = ReadOp(chunks[0]);
            int cursor = kind == 3 ? 24 : 20;
            if (kind == 3)
            {
                actor = ReadULong(chunks[0], cursor);
                cursor += 8;
            }
            int nameLength = chunks[0][cursor];
            cursor++;
            peer = System.Text.Encoding.UTF8.GetString(chunks[0], cursor, nameLength);
            cursor += nameLength;
            created = unchecked((long)ReadULong(chunks[0], cursor));
            cursor += 8;
            frequency = ReadInt(chunks[0], cursor);
            cursor += 4;
            int total = ReadInt(chunks[0], cursor);
            cursor += 4;
            if (frequency < 8000 || frequency > 16000 || total <= 0 || total > frequency * 6) return "malformed_header";
            int summed = SampleCount(chunks[0], cursor);
            if (summed < 0) return "malformed_size";
            for (int index = 1; index < chunks.Length; index++)
            {
                string next = Reject(chunks[index]);
                if (next != null) return next;
                if (chunks[index][2] != index || chunks[index][0] != chunks[0][0] || chunks[index][1] != kind || chunks[index][3] != chunks.Length) return "malformed_header";
                for (int header = 4; header < 20; header++) if (chunks[index][header] != chunks[0][header]) return "key_conflict";
                if (kind == 3 && ReadOp(chunks[index]) != operationId) return "op_conflict";
                int at = kind == 3 ? 24 : 20;
                int part = SampleCount(chunks[index], at);
                if (part < 0) return "malformed_size";
                summed += part;
            }
            if (summed != total) return "malformed_size";
            pcm = new float[total];
            int filled = ReadPcm(chunks[0], cursor, pcm, 0);
            for (int index = 1; index < chunks.Length; index++)
            {
                int at = kind == 3 ? 24 : 20;
                filled += ReadPcm(chunks[index], at, pcm, filled);
            }
            return filled == total ? null : "malformed_size";
        }

        static int ReadPcm(byte[] packet, int cursor, float[] target, int offset)
        {
            int samples = (packet.Length - cursor) / 2;
            for (int i = 0; i < samples; i++)
            {
                short value = (short)(packet[cursor] | (packet[cursor + 1] << 8));
                target[offset + i] = value / 32767f;
                cursor += 2;
            }
            return samples;
        }

        static void WriteULong(byte[] packet, int cursor, ulong value)
        {
            for (int i = 0; i < 8; i++) packet[cursor + i] = (byte)((value >> (8 * i)) & 255);
        }

        static ulong ReadULong(byte[] packet, int cursor)
        {
            ulong value = 0;
            for (int i = 0; i < 8; i++) value |= (ulong)packet[cursor + i] << (8 * i);
            return value;
        }

        static void WriteInt(byte[] packet, int cursor, int value)
        {
            packet[cursor] = (byte)(value & 255);
            packet[cursor + 1] = (byte)((value >> 8) & 255);
            packet[cursor + 2] = (byte)((value >> 16) & 255);
            packet[cursor + 3] = (byte)((value >> 24) & 255);
        }

        static int ReadInt(byte[] packet, int cursor)
        {
            return (packet[cursor] & 255) | ((packet[cursor + 1] & 255) << 8) | ((packet[cursor + 2] & 255) << 16) | ((packet[cursor + 3] & 255) << 24);
        }
    }

    internal static class VoiceEpoch
    {
        internal static int Advance(int current)
        {
            if (current < 0) return 1;
            return current + 1;
        }

        internal static int Adopt(int localCounter, int announced)
        {
            if (announced > 0) return announced;
            return 0;
        }

        internal static string Decide(int currentEpoch, int packetEpoch)
        {
            if (currentEpoch <= 0) return "epoch_unknown";
            if (packetEpoch != currentEpoch) return "stale_epoch";
            return null;
        }
    }

    internal struct EpochReply
    {
        internal ulong Peer;
        internal int Epoch;
        internal int Count;
    }

    internal static class EpochSync
    {
        internal const int RequestLimit = 2;

        internal static bool AllowRequest(int sent)
        {
            return sent >= 0 && sent < RequestLimit;
        }

        internal static bool AllowReply(EpochReply[] table, ulong peer, int epoch)
        {
            if (table == null || peer == 0UL || epoch <= 0) return false;
            int free = -1;
            for (int i = 0; i < table.Length; i++)
            {
                if (table[i].Peer == peer)
                {
                    if (table[i].Epoch != epoch)
                    {
                        table[i].Epoch = epoch;
                        table[i].Count = 1;
                        return true;
                    }
                    if (table[i].Count >= RequestLimit) return false;
                    table[i].Count++;
                    return true;
                }
                if (table[i].Peer == 0UL && free < 0) free = i;
            }
            if (free < 0) return false;
            table[free].Peer = peer;
            table[free].Epoch = epoch;
            table[free].Count = 1;
            return true;
        }

        internal static void Forget(EpochReply[] table, ulong peer)
        {
            if (table == null) return;
            for (int i = 0; i < table.Length; i++) if (table[i].Peer == peer) table[i].Peer = 0UL;
        }
    }

    internal static class PlaybackLedger
    {
        const int Max = 128;
        struct Row
        {
            public int Generation;
            public ulong Sender;
            public int Op;
            public ulong Actor;
            public float At;
            public int Duplicates;
        }

        struct ActorBind
        {
            public ulong Actor;
            public int Instance;
            public int Generation;
            public float ReboundAt;
            public bool Live;
        }

        static readonly Row[] rows = new Row[Max];
        static readonly ActorBind[] actors = new ActorBind[Max];
        static int used;
        static int actorCount;

        internal static int Count { get { return used; } }

        internal static void Clear() { used = 0; actorCount = 0; }

        internal static string Claim(ulong actor, int instance, int generation, float now)
        {
            for (int i = 0; i < actorCount; i++)
            {
                if (!actors[i].Live || actors[i].Actor != actor) continue;
                if (actors[i].Instance != instance)
                {
                    if (generation <= actors[i].Generation) return "stale_actor";
                    actors[i].Instance = instance;
                    actors[i].Generation = generation;
                    actors[i].ReboundAt = now;
                }
                return null;
            }
            if (actorCount == Max) return "ledger_full";
            actors[actorCount].Actor = actor;
            actors[actorCount].Instance = instance;
            actors[actorCount].Generation = generation;
            actors[actorCount].ReboundAt = now;
            actors[actorCount].Live = true;
            actorCount++;
            return null;
        }

        internal static string Accept(int currentGeneration, int packetGeneration, ulong sender, int op, ulong actor, float now)
        {
            if (packetGeneration != currentGeneration) return "stale_generation";
            for (int i = 0; i < used; i++)
            {
                if (rows[i].Generation != currentGeneration || rows[i].Sender != sender || rows[i].Op != op) continue;
                if (rows[i].Actor != actor) return "actor_conflict";
                rows[i].Duplicates++;
                return "duplicate";
            }
            if (used == Max)
            {
                int oldest = 0;
                for (int i = 1; i < used; i++) if (rows[i].At < rows[oldest].At) oldest = i;
                if (now - rows[oldest].At < 8f) return "ledger_full";
                rows[oldest] = rows[used - 1];
                used--;
            }
            rows[used].Generation = currentGeneration;
            rows[used].Sender = sender;
            rows[used].Op = op;
            rows[used].Actor = actor;
            rows[used].At = now;
            rows[used].Duplicates = 0;
            used++;
            return null;
        }
    }
}
