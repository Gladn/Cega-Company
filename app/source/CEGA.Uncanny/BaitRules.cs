using System;

namespace CEGACompany
{
    public enum EnemyKind
    {
        Masked,
        Bracken,
        Faceless,
        Observer,
        Hoarder,
        CoilHead,
        Jester,
        Dog,
        Keeper,
        Other
    }

    public enum BaitSound
    {
        None,
        Meow,
        MeowAlarm,
        MeowDouble,
        Footsteps,
        Item
    }

    public struct BaitOffer
    {
        public bool Meow;
        public bool Steps;
        public bool Items;
        public bool Live;
    }

    public struct BaitQuery
    {
        public bool Enabled;
        public BaitOffer Offer;
        public float Distance;
        public float Now;
        public float LastOwn;
        public float LastLobby;
        public int Active;
        public int UsedThisLanding;
        public bool Attacking;
        public bool Stunned;
        public bool Dead;
        public bool Special;
        public bool VoiceBusy;
        public bool VanillaBusy;
        public bool CatNearby;
        public int ConsecutiveMeows;
        public int Roll;
        public bool MeowReady;
        public bool AlarmReady;
        public bool StepsReady;
        public bool ItemsReady;
        public bool ItemsEnabled;
    }

    public static class BaitRules
    {
        public static BaitOffer OfferFor(EnemyKind kind, bool maskedOn, bool brackenOn, bool othersOn)
        {
            BaitOffer offer = new BaitOffer();
            if (kind == EnemyKind.Masked)
            {
                offer.Meow = true;
                offer.Steps = true;
                offer.Items = true;
                offer.Live = maskedOn;
            }
            else if (kind == EnemyKind.Bracken)
            {
                offer.Meow = true;
                offer.Live = brackenOn;
            }
            else if (kind == EnemyKind.Faceless)
            {
                offer.Meow = true;
                offer.Steps = true;
                offer.Live = othersOn;
            }
            else if (kind == EnemyKind.Observer)
            {
                offer.Meow = true;
                offer.Live = othersOn;
            }
            else if (kind == EnemyKind.Hoarder)
            {
                offer.Items = true;
                offer.Live = othersOn;
            }
            return offer;
        }

        public static BaitSound Choose(BaitQuery query)
        {
            if (!query.Enabled || !query.Offer.Live) return BaitSound.None;
            if (query.Attacking || query.Stunned || query.Dead || query.Special || query.VanillaBusy) return BaitSound.None;
            if (query.Distance < 5f || query.Distance > 25f) return BaitSound.None;
            if (query.Now - query.LastOwn < 40f || query.Now - query.LastLobby < 15f) return BaitSound.None;
            if (query.Active >= 1 || query.UsedThisLanding >= 5) return BaitSound.None;
            int roll = query.Roll % 100;
            if (roll < 0) roll += 100;
            if (roll >= 8) return BaitSound.None;
            int meows = query.ConsecutiveMeows;
            if (meows >= 2 && query.Now - query.LastOwn >= 120f) meows = 0;
            bool meow = query.Offer.Meow && query.MeowReady && meows < 2 && !query.VoiceBusy;
            int weight = query.Offer.Meow && !query.Offer.Steps ? 60 : 35;
            if (query.CatNearby) weight = weight / 2;
            if (meow && roll < weight)
            {
                if (meows == 0 && query.AlarmReady && roll % 5 == 0) return BaitSound.MeowAlarm;
                if (meows == 0 && (roll & 1) == 0) return BaitSound.MeowDouble;
                return BaitSound.Meow;
            }
            bool steps = query.Offer.Steps && query.StepsReady;
            bool items = query.Offer.Items && query.ItemsReady && query.ItemsEnabled;
            if (steps && (!items || (roll & 1) == 0)) return BaitSound.Footsteps;
            if (items) return BaitSound.Item;
            return BaitSound.None;
        }

        public static int MeowCount(BaitSound sound)
        {
            if (sound == BaitSound.Meow || sound == BaitSound.MeowAlarm) return 1;
            if (sound == BaitSound.MeowDouble) return 2;
            return 0;
        }
    }

    public static class BaitWire
    {
        public const int Size = 22;

        public static void Write(byte[] buffer, int round, int eventId, ulong objectId, byte sound, byte gapTenths)
        {
            if (buffer == null || buffer.Length < Size) throw new ArgumentException("buffer");
            WriteInt(buffer, 0, round);
            WriteInt(buffer, 4, eventId);
            WriteULong(buffer, 8, objectId);
            buffer[16] = sound;
            buffer[17] = gapTenths;
            buffer[18] = (byte)'C';
            buffer[19] = (byte)'B';
            buffer[20] = 1;
            buffer[21] = 0;
        }

        public static bool Read(byte[] buffer, out int round, out int eventId, out ulong objectId, out byte sound, out byte gapTenths)
        {
            round = 0;
            eventId = 0;
            objectId = 0UL;
            sound = 0;
            gapTenths = 0;
            if (buffer == null || buffer.Length < Size) return false;
            if (buffer[18] != (byte)'C' || buffer[19] != (byte)'B' || buffer[20] != 1) return false;
            round = ReadInt(buffer, 0);
            eventId = ReadInt(buffer, 4);
            objectId = ReadULong(buffer, 8);
            sound = buffer[16];
            gapTenths = buffer[17];
            return sound >= 1 && sound <= 5;
        }

        public static float GapSeconds(byte tenths)
        {
            if (tenths < 8) tenths = 8;
            if (tenths > 20) tenths = 20;
            return tenths / 10f;
        }

        public static byte GapTenths(int eventId)
        {
            int tenths = 8 + (eventId & 15);
            if (tenths > 20) tenths = 20;
            return (byte)tenths;
        }

        static void WriteInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        static void WriteULong(byte[] buffer, int offset, ulong value)
        {
            for (int i = 0; i < 8; i++) buffer[offset + i] = (byte)(value >> (8 * i));
        }

        static int ReadInt(byte[] buffer, int offset)
        {
            return buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24);
        }

        static ulong ReadULong(byte[] buffer, int offset)
        {
            ulong value = 0UL;
            for (int i = 0; i < 8; i++) value |= (ulong)buffer[offset + i] << (8 * i);
            return value;
        }
    }
}
