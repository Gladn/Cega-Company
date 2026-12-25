using System;
using Cega.SoloAdmin;

static class SoloAdminHarness
{
    static int Main()
    {
        int cases = 0;
        for (int mask = 0; mask < 16; mask++)
        {
            bool listening = (mask & 1) != 0, host = (mask & 2) != 0;
            bool local = (mask & 4) != 0, living = (mask & 8) != 0;
            for (int count = 0; count <= 3; count++)
            {
                bool expected = mask == 15 && count == 1;
                if (SoloPolicy.Allows(listening, host, count, local, living) != expected)
                {
                    Console.Error.WriteLine("Unexpected authority decision: " + mask + "/" + count);
                    return 1;
                }
                cases++;
            }
        }
        Console.WriteLine("PASS: solo authority policy, " + cases + " cases.");
        return 0;
    }
}
