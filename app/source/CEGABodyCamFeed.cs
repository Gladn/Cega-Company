using System;

namespace CEGACompany
{
    public static class BodyCamFeed
    {
        public const float HeadX = 0.07f;
        public const float HeadY = 0f;
        public const float HeadZ = 0.125f;

        public static int WallSlot(int externalSlot, int currentSlot, int count, bool currentIsWall)
        {
            if (count < 1) return -1;
            if (externalSlot >= 0 && externalSlot < count) return externalSlot;
            if (currentIsWall && currentSlot >= 0 && currentSlot < count) return currentSlot;
            if (count > 2) return 2;
            return -1;
        }

        internal static bool CopyOriginalFeed<T>(T[] oldScreen, int oldSlot, T[] newScreen, int newSlot)
        {
            if (oldSlot < 0 || oldSlot >= oldScreen.Length || newSlot < 0 || newSlot >= newScreen.Length)
                return false;
            if (ReferenceEquals(oldScreen, newScreen) && oldSlot == newSlot) return false;
            oldScreen[oldSlot] = newScreen[newSlot];
            return true;
        }

        public static int OtherPlayer(int targeted, int local, int count, Func<int, bool> usable)
        {
            if (count <= 1 || targeted < 0 || targeted >= count) return targeted;
            if (local < 0 || local >= count || targeted != local) return targeted;
            for (int step = 1; step < count; step++)
            {
                int index = (local + step) % count;
                if (usable != null && usable(index)) return index;
            }
            return targeted;
        }

        public static bool IsFaceBone(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.Equals("spine.004", StringComparison.OrdinalIgnoreCase)) return true;
            if (name.Equals("spine.004_end", StringComparison.OrdinalIgnoreCase)) return true;
            if (name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("jaw", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return name.StartsWith("eye", StringComparison.OrdinalIgnoreCase);
        }
    }
}
