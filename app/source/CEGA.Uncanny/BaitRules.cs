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
        Other,
        GhostGirl, Nutcracker, SnareFlea, Spider, Thumper,
        BaboonHawk, Butler, Maneater, KidnapperFox
    }

    public enum BaitSound
    {
        None,
        Meow,
        MeowAlarm,
        MeowDouble,
        Footsteps,
        Item, Running, DistantFootsteps, ItemDrop, ItemPickup, DoorOpen, DoorClose, MetalImpact, FlashlightClick, RadioStatic, CatDistress
    }

    [Flags]
    public enum BaitCategory
    {
        None = 0, CatSingle = 1, CatDouble = 2, Alarm = 4,
        Footsteps = 8, ItemInteraction = 16, Running = 32,
        DistantFootsteps = 64, ItemDrop = 128, ItemPickup = 256,
        DoorOpen = 512, DoorClose = 1024, MetalImpact = 2048,
        FlashlightClick = 4096, RadioStatic = 8192, CatDistress = 16384
    }

    public static class BaitCatalog
    {
        // The catalog describes intended sounds. Playback also requires a resolved
        // asset and an explicitly enabled profile.
        public static BaitCategory Categories(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Masked: return BaitCategory.Footsteps | BaitCategory.Running | BaitCategory.ItemInteraction | BaitCategory.DoorOpen | BaitCategory.DoorClose | BaitCategory.RadioStatic;
                case EnemyKind.Bracken: return BaitCategory.Footsteps | BaitCategory.DistantFootsteps | BaitCategory.CatSingle | BaitCategory.CatDouble;
                case EnemyKind.GhostGirl: return BaitCategory.DistantFootsteps | BaitCategory.ItemInteraction;
                case EnemyKind.CoilHead:
                case EnemyKind.Nutcracker: return BaitCategory.Footsteps | BaitCategory.MetalImpact;
                case EnemyKind.SnareFlea: return BaitCategory.ItemInteraction | BaitCategory.CatSingle;
                case EnemyKind.Spider: return BaitCategory.ItemInteraction | BaitCategory.Footsteps;
                case EnemyKind.Thumper: return BaitCategory.Running | BaitCategory.MetalImpact;
                case EnemyKind.Hoarder: return BaitCategory.ItemPickup | BaitCategory.ItemDrop;
                case EnemyKind.Jester: return BaitCategory.DoorOpen | BaitCategory.DoorClose | BaitCategory.ItemInteraction;
                case EnemyKind.Keeper: return BaitCategory.DistantFootsteps;
                case EnemyKind.BaboonHawk: return BaitCategory.CatSingle | BaitCategory.CatDouble | BaitCategory.ItemInteraction | BaitCategory.Footsteps;
                case EnemyKind.Butler: return BaitCategory.DoorOpen | BaitCategory.DoorClose | BaitCategory.Footsteps | BaitCategory.ItemInteraction;
                case EnemyKind.Maneater: return BaitCategory.CatSingle | BaitCategory.CatDistress | BaitCategory.ItemInteraction;
                case EnemyKind.KidnapperFox: return BaitCategory.CatSingle | BaitCategory.DistantFootsteps;
                default: return BaitCategory.None;
            }
        }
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
        public bool UseCatalog;
        public BaitCategory Available;
        public BaitCategory Allowed;
        public int[] Weights;
        public int SelectionRoll;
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
            else
            {
                BaitCategory categories = BaitCatalog.Categories(kind);
                offer.Meow = (categories & (BaitCategory.CatSingle | BaitCategory.CatDouble | BaitCategory.CatDistress)) != 0;
                offer.Steps = (categories & BaitCategory.Footsteps) != 0;
                offer.Items = (categories & BaitCategory.ItemInteraction) != 0;
                offer.Live = othersOn && categories != BaitCategory.None && kind != EnemyKind.BaboonHawk;
            }
            return offer;
        }

        public static BaitSound Choose(BaitQuery query)
        {
            if (!query.Enabled || !query.Offer.Live) return BaitSound.None;
            if (query.VoiceBusy || query.Attacking || query.Stunned || query.Dead || query.Special || query.VanillaBusy) return BaitSound.None;
            if (query.Distance < 5f || query.Distance > 25f) return BaitSound.None;
            if (query.Now - query.LastOwn < 40f || query.Now - query.LastLobby < 15f) return BaitSound.None;
            if (query.Active >= 1 || query.UsedThisLanding >= 5) return BaitSound.None;
            int roll = query.Roll % 100;
            if (roll < 0) roll += 100;
            if (roll >= 8) return BaitSound.None;
            if (query.UseCatalog)
            {
                BaitCategory choices = query.Allowed & query.Available;
                if (query.ConsecutiveMeows >= 2 && query.Now - query.LastOwn < 120f)
                    choices &= ~(BaitCategory.CatSingle | BaitCategory.CatDouble | BaitCategory.Alarm | BaitCategory.CatDistress);
                int count = 0;
                for (int n = 0; n < 15; n++)
                    if ((choices & (BaitCategory)(1 << n)) != 0) count += Weight(query.Weights, n);
                if (count == 0) return BaitSound.None;
                int selected = (query.SelectionRoll & int.MaxValue) % count;
                for (int n = 0; n < 15; n++)
                {
                    BaitCategory category = (BaitCategory)(1 << n);
                    if ((choices & category) == 0) continue;
                    int categoryWeight = Weight(query.Weights, n);
                    if (selected < categoryWeight) return SoundFor(category);
                    selected -= categoryWeight;
                }
                return BaitSound.None;
            }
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

        static int Weight(int[] weights, int index)
        {
            return weights == null || index >= weights.Length ? 1 : Math.Max(0, Math.Min(100, weights[index]));
        }

        public static BaitSound SoundFor(BaitCategory category)
        {
            switch (category)
            {
                case BaitCategory.CatSingle: return BaitSound.Meow;
                case BaitCategory.CatDouble: return BaitSound.MeowDouble;
                case BaitCategory.Alarm: return BaitSound.MeowAlarm;
                case BaitCategory.Footsteps: return BaitSound.Footsteps;
                case BaitCategory.ItemInteraction: return BaitSound.Item;
                case BaitCategory.Running: return BaitSound.Running;
                case BaitCategory.DistantFootsteps: return BaitSound.DistantFootsteps;
                case BaitCategory.ItemDrop: return BaitSound.ItemDrop;
                case BaitCategory.ItemPickup: return BaitSound.ItemPickup;
                case BaitCategory.DoorOpen: return BaitSound.DoorOpen;
                case BaitCategory.DoorClose: return BaitSound.DoorClose;
                case BaitCategory.MetalImpact: return BaitSound.MetalImpact;
                case BaitCategory.FlashlightClick: return BaitSound.FlashlightClick;
                case BaitCategory.RadioStatic: return BaitSound.RadioStatic;
                case BaitCategory.CatDistress: return BaitSound.CatDistress;
                default: return BaitSound.None;
            }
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
        public const int Size = 34;

        public static void Write(byte[] buffer, int round, int eventId, ulong objectId, byte sound, byte gapTenths)
        {
            Write(buffer, round, eventId, objectId, sound, gapTenths, 0d, 0u);
        }

        public static void Write(byte[] buffer, int round, int eventId, ulong objectId, byte sound, byte gapTenths, double serverTime, uint clipHash)
        {
            if (buffer == null || buffer.Length < Size) throw new ArgumentException("buffer");
            WriteInt(buffer, 0, round);
            WriteInt(buffer, 4, eventId);
            WriteULong(buffer, 8, objectId);
            buffer[16] = sound;
            buffer[17] = gapTenths;
            buffer[18] = (byte)'C';
            buffer[19] = (byte)'B';
            buffer[20] = 2;
            buffer[21] = 0;
            WriteULong(buffer, 22, unchecked((ulong)BitConverter.DoubleToInt64Bits(serverTime)));
            WriteInt(buffer, 30, unchecked((int)clipHash));
        }

        public static uint ClipHash(byte[] buffer)
        {
            return buffer == null || buffer.Length < Size ? 0u : unchecked((uint)ReadInt(buffer, 30));
        }

        public static uint HashName(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0u;
            uint hash = 2166136261u;
            for (int i = 0; i < name.Length; i++) hash = unchecked((hash ^ name[i]) * 16777619u);
            return hash == 0u ? 1u : hash;
        }

        public static double ServerTime(byte[] buffer)
        {
            if (buffer == null || buffer.Length < Size) return double.NaN;
            return BitConverter.Int64BitsToDouble(unchecked((long)ReadULong(buffer, 22)));
        }

        public static bool Fresh(double sent, double now)
        {
            return !double.IsNaN(sent) && !double.IsInfinity(sent) && now >= sent - 1d && now - sent <= 8d;
        }

        public static bool Read(byte[] buffer, out int round, out int eventId, out ulong objectId, out byte sound, out byte gapTenths)
        {
            round = 0;
            eventId = 0;
            objectId = 0UL;
            sound = 0;
            gapTenths = 0;
            if (buffer == null || buffer.Length < Size) return false;
            if (buffer[18] != (byte)'C' || buffer[19] != (byte)'B' || buffer[20] != 2) return false;
            round = ReadInt(buffer, 0);
            eventId = ReadInt(buffer, 4);
            objectId = ReadULong(buffer, 8);
            sound = buffer[16];
            gapTenths = buffer[17];
            return sound >= 1 && sound <= (byte)BaitSound.CatDistress;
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
