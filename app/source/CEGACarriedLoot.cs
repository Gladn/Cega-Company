using System;

namespace CEGACompany
{
    public static class CarriedLoot
    {
        public const int DefaultChancePercent = 60;
        public const int DropValueCap = 12;

        public static bool Carry(int seed, int networkId, int chancePercent)
        {
            if (chancePercent <= 0) return false;
            if (chancePercent >= 100) return true;
            uint mix = unchecked((uint)seed) * 2246822519u ^ unchecked((uint)networkId);
            return (mix % 100u) < (uint)chancePercent;
        }

        public static int Choose(int seed, int networkId, int count)
        {
            if (count <= 0) return -1;
            uint mix = unchecked((uint)seed) + unchecked((uint)networkId) * 16777619u;
            return (int)(mix % (uint)count);
        }

        public static bool Eligible(bool scrap, bool twoHanded, bool twoHandedAnimation, string name)
        {
            if (!scrap || twoHanded || twoHandedAnimation || string.IsNullOrEmpty(name)) return false;
            string lower = name.ToLowerInvariant();
            string[] banned = {
                "mine", "grenade", "knife", "gun", "shotgun", "jetpack", "apparatus", "gift", "easter",
                "whoopie", "inhal", "tzp", "shovel", "ladder", "radar", "hive", "bee", "sign"
            };
            for (int i = 0; i < banned.Length; i++) if (lower.IndexOf(banned[i], StringComparison.Ordinal) >= 0) return false;
            string[] vanilla = {
                "airhorn", "bell", "big bolt", "bottles", "candy", "cash register", "chemical jug",
                "clown horn", "coffee mug", "comedy", "cookie mold", "dust pan", "egg beater",
                "fancy lamp", "flask", "gold bar", "golden cup", "hair brush", "homemade flashbang",
                "jar of pickles", "large axle", "laser pointer", "magic 7 ball", "magnifying glass",
                "old phone", "painting", "perfume bottle", "pill bottle", "plastic fish", "red soda",
                "remote", "ring", "rubber ducky", "steering wheel", "stop sign", "tea kettle",
                "teeth", "toothpaste", "toy cube", "toy robot", "v-type engine", "yield sign",
                "soccer ball", "control pad"
            };
            for (int i = 0; i < vanilla.Length; i++) if (lower == vanilla[i]) return true;
            return false;
        }

        public static int DisplayValue(int minValue, int maxValue, int seed, int networkId)
        {
            int min = Math.Max(0, minValue);
            int max = Math.Max(min, maxValue);
            if (max == min) return Math.Max(1, min);
            uint mix = unchecked((uint)seed) * 3266489917u ^ unchecked((uint)networkId);
            return min + (int)(mix % (uint)(max - min + 1));
        }

        public static int DropValue(int minValue)
        {
            int basis = Math.Max(0, minValue);
            int quarter = Math.Max(1, basis / 4);
            return Math.Min(DropValueCap, quarter);
        }

        // A delayed price sync is valid only for the generation that scheduled it.
        // A drop bumps the generation, so the old coroutine must not send the carried price.
        public struct DropStep
        {
            public bool DoSpawn;
            public bool DoPrice;
            public bool DoFall;
            public bool DoSync;
            public bool PriceFailed;
            public string Reason;
        }

        public static DropStep Advance(bool spawned, bool priced, bool priceFailed, bool fell, bool synced, int expected, int actual)
        {
            DropStep step = new DropStep();
            step.DoSpawn = !spawned;
            step.DoPrice = spawned && !priced && !priceFailed;
            step.PriceFailed = step.DoPrice && actual != expected;
            step.Reason = step.PriceFailed ? "price_mismatch" : null;
            bool pricedNow = priced || (step.DoPrice && !step.PriceFailed);
            bool failedNow = priceFailed || step.PriceFailed;
            step.DoFall = spawned && !fell;
            step.DoSync = pricedNow && !failedNow && !synced;
            return step;
        }

        public static int DelayedScrapValue(int scheduledGeneration, int currentGeneration, int liveValue)
        {
            if (scheduledGeneration != currentGeneration) return -1;
            return liveValue;
        }
    }
}
