using System;

namespace CEGACompany
{
    internal static class VoiceWire
    {
        internal static byte[] KeyFor(int kind, byte[] phraseKey, int operationId)
        {
            if (kind != 3) return phraseKey;
            byte[] key = new byte[16];
            key[0] = (byte)(operationId & 255);
            key[1] = (byte)((operationId >> 8) & 255);
            key[2] = (byte)((operationId >> 16) & 255);
            key[3] = (byte)((operationId >> 24) & 255);
            return key;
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
            if (kind == 2)
            {
                if (packet[0] != 1 || packet.Length < 20) return "malformed_header";
                if (packet[2] != 0) return PcmTail(packet, 20);
                return null;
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

        static string PcmTail(byte[] packet, int pcm)
        {
            int bytes = packet.Length - pcm;
            if (bytes < 0) return "malformed_header";
            if ((bytes & 1) != 0) return "malformed_size";
            return null;
        }
    }
}
