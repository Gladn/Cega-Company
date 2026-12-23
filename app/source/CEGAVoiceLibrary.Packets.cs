using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;

namespace CEGACompany
{
    internal static partial class VoiceLibrary
    {
        internal sealed class WireClip
        {
            public int Kind;
            public ulong ObjectId;
            public string PeerId;
            public long CreatedUtc;
            public int Frequency;
            public float[] Pcm;
            public int PlaybackOp;
            public int Generation;
        }

        internal struct WireChunk
        {
            public bool Ok;
            public int Kind;
            public int Index;
            public int Count;
            public string Key;
        }

        internal static byte[] PackHello(string peer)
        {
            if (!ValidPeer(peer)) return null;
            byte[] name = Encoding.UTF8.GetBytes(peer);
            if (name.Length == 0 || name.Length > 80) return null;
            byte[] packet = new byte[4 + name.Length];
            packet[0] = 1;
            packet[1] = 1;
            packet[2] = (byte)name.Length;
            Array.Copy(name, 0, packet, 3, name.Length);
            packet[3 + name.Length] = (byte)VoiceWire.Protocol;
            return packet;
        }

        internal static string ReadHello(byte[] packet)
        {
            if (packet == null || packet.Length < 4 || packet[0] != 1 || packet[1] != 1) return null;
            int length = packet[2];
            if (length <= 0 || length > 80) return null;
            if (packet.Length != 3 + length && packet.Length != 4 + length) return null;
            string peer = Encoding.UTF8.GetString(packet, 3, length);
            return ValidPeer(peer) ? peer : null;
        }

        internal static int ReadHelloVersion(byte[] packet)
        {
            if (ReadHello(packet) == null) return 0;
            return VoiceWire.HelloVersion(packet);
        }

        internal static byte[][] PackPhrase(Phrase phrase, int kind, ulong objectId)
        {
            return PackPhrase(phrase, kind, objectId, 0);
        }

        internal static byte[][] PackPhrase(Phrase phrase, int kind, ulong objectId, int operationId)
        {
            return PackPhrase(phrase, kind, objectId, operationId, 0);
        }

        internal static byte[][] PackPhrase(Phrase phrase, int kind, ulong objectId, int operationId, int generation)
        {
            if (phrase == null || phrase.Pcm == null || (kind != 2 && kind != 3) || !ValidPeer(phrase.PeerId)) return null;
            Guid parsed;
            if (!Guid.TryParseExact(phrase.Id, "N", out parsed)) return null;
            int frequency = phrase.Frequency;
            float[] pcm = phrase.Pcm;
            if (frequency > WireRate)
            {
                pcm = Downsample(pcm, frequency, WireRate);
                frequency = WireRate;
            }
            int max = frequency * (int)MaxSeconds;
            if (pcm.Length > max)
            {
                float[] cut = new float[max];
                Array.Copy(pcm, 0, cut, 0, max);
                pcm = cut;
            }
            if (pcm.Length == 0) return null;
            byte[] name = Encoding.UTF8.GetBytes(phrase.PeerId);
            if (name.Length == 0 || name.Length > 80) return null;
            int count = (pcm.Length + WireChunkSamples - 1) / WireChunkSamples;
            if (count > 200) return null;
            byte[] key = VoiceWire.KeyFor(kind, parsed.ToByteArray(), operationId, generation);
            byte[][] packets = new byte[count][];
            int offset = 0;
            for (int index = 0; index < count; index++)
            {
                int take = Math.Min(WireChunkSamples, pcm.Length - offset);
                packets[index] = VoiceWire.BuildChunk(kind, index, count, key, operationId, objectId, name, phrase.CreatedUtc, frequency, pcm.Length, pcm, offset, take);
                if (packets[index] == null) return null;
                offset += take;
            }
            return packets;
        }

        internal static WireChunk Peek(byte[] packet)
        {
            WireChunk chunk = new WireChunk();
            if (!VoiceWire.Compatible(packet)) return chunk;
            chunk.Kind = packet[1];
            if (chunk.Kind == 1)
            {
                chunk.Ok = ReadHello(packet) != null;
                chunk.Count = 1;
                return chunk;
            }
            if ((chunk.Kind != 2 && chunk.Kind != 3) || packet.Length < 20) return chunk;
            chunk.Index = packet[2];
            chunk.Count = packet[3];
            if (chunk.Count <= 0 || chunk.Count > 200 || chunk.Index >= chunk.Count) return chunk;
            byte[] key = new byte[16];
            Array.Copy(packet, 4, key, 0, 16);
            chunk.Key = new Guid(key).ToString("N");
            chunk.Ok = true;
            return chunk;
        }

        internal static WireClip Unpack(byte[][] chunks)
        {
            float[] pcm;
            int operationId;
            ulong actor;
            int kind;
            string peer;
            long created;
            int frequency;
            if (VoiceWire.Join(chunks, out pcm, out operationId, out actor, out kind, out peer, out created, out frequency) != null) return null;
            if (!ValidPeer(peer)) return null;
            WireClip clip = new WireClip();
            clip.Kind = kind;
            clip.PlaybackOp = operationId;
            clip.ObjectId = actor;
            clip.PeerId = peer;
            clip.CreatedUtc = created;
            clip.Frequency = frequency;
            clip.Pcm = pcm;
            clip.Generation = chunks[0] == null ? 0 : VoiceWire.ReadGeneration(chunks[0]);
            return clip;
        }

    }
}
