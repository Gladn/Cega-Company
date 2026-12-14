using System.Collections.Generic;

namespace CEGACompany
{
    public static class PlayerEmote
    {
        public static void Remember(List<int> used, int emoteId)
        {
            if (used == null || emoteId < 0 || used.Contains(emoteId)) return;
            used.Add(emoteId);
        }

        public static int Pick(int proposed, int[] used, int salt)
        {
            if (used == null || used.Length == 0) return -1;
            for (int i = 0; i < used.Length; i++) if (used[i] == proposed) return proposed;
            int index = salt % used.Length;
            if (index < 0) index += used.Length;
            return used[index];
        }
    }
}
