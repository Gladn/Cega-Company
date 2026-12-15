using System;

namespace CEGACompany
{
    static class VoicePolicyHarness
    {
        static int Main()
        {
            if (VoicePolicy.Profile("FlowermanAI") != "Stealth") return Fail("bracken");
            if (VoicePolicy.Profile("BlobAI") != "Silent") return Fail("blob");
            if (VoicePolicy.Profile("BaboonBirdAI") != "Social") return Fail("baboon");
            if (VoicePolicy.Profile("MaskedPlayerEnemy") != "Impersonator") return Fail("masked");
            if (VoicePolicy.MayStart("Silent", true, false, false, false)) return Fail("silent spoke");
            if (VoicePolicy.MayStart("Stealth", false, false, false, false)) return Fail("unknown stealth");
            if (!VoicePolicy.MayStart("Stealth", true, false, false, false)) return Fail("idle stealth");
            if (VoicePolicy.MayStart("Stealth", true, true, false, false)) return Fail("stalk");
            if (VoicePolicy.MayStart("Aggressive", true, false, true, false)) return Fail("attack");
            if (VoicePolicy.Gap("Stealth", 0f) != 120f || VoicePolicy.Gap("Stealth", 1f) != 240f) return Fail("stealth gap");
            if (VoicePolicy.Gap("Social", 0f) != 25f || VoicePolicy.Gap("Aggressive", 1f) != 120f) return Fail("other gap");
            Console.WriteLine("PASS");
            return 0;
        }

        static int Fail(string message)
        {
            Console.Error.WriteLine(message);
            return 1;
        }
    }
}
