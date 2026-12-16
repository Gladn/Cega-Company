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
    }
}
