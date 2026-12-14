using System;

namespace CEGACompany
{
    public static class CrewLook
    {
        public static int Choose(int seed, int networkId, bool[] crew)
        {
            if (crew == null || crew.Length == 0) return -1;
            int count = 0;
            for (int i = 0; i < crew.Length; i++) if (crew[i]) count++;
            if (count == 0) return -1;
            uint mix = unchecked((uint)seed) + unchecked((uint)networkId);
            int pick = (int)(mix % (uint)count);
            for (int i = 0; i < crew.Length; i++)
            {
                if (!crew[i]) continue;
                if (pick == 0) return i;
                pick--;
            }
            return -1;
        }
    }
}
