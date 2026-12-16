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
            if (VoicePolicy.AdjustVoiceInterval("Stealth", 0f, false, 27.27f, 63.64f) != 27.27f) return Fail("legacy interval");
            if (VoicePolicy.AdjustVoiceInterval("Neutral", 0f, false, 400f, 10f) != 300f) return Fail("span clamp");
            if (VoicePolicy.Gap("Silent", 0f) < 5f) return Fail("silent spin");
            int brackenPresent = VoicePolicy.AngerMode | VoicePolicy.Kill | VoicePolicy.Carry | VoicePolicy.Meter;
            VoicePolicy.Gate missing = VoicePolicy.Read("FlowermanAI", 0, 0, 0.4f);
            if (missing.Known) return Fail("missing member looked known");
            VoicePolicy.Gate bracken = VoicePolicy.Read("FlowermanAI", brackenPresent, 0, 0.4f);
            if (!bracken.Known || !bracken.Stalking || bracken.Attacking) return Fail("bracken stalk");
            VoicePolicy.Gate angry = VoicePolicy.Read("FlowermanAI", brackenPresent, VoicePolicy.AngerMode, 1f);
            if (!angry.Attacking || angry.Stalking) return Fail("bracken attack");
            int girlPresent = VoicePolicy.Haunting | VoicePolicy.Approached;
            VoicePolicy.Gate girl = VoicePolicy.Read("DressGirlAI", girlPresent, VoicePolicy.Haunting, 0f);
            if (!girl.Known || !girl.Stalking) return Fail("ghost");
            int fleaPresent = VoicePolicy.Cling | VoicePolicy.Dropping | VoicePolicy.Chasing;
            VoicePolicy.Gate flea = VoicePolicy.Read("CentipedeAI", fleaPresent, VoicePolicy.Cling, 0f);
            if (!flea.Attacking) return Fail("flea");
            if (VoicePolicy.MayStart("Stealth", bracken.Known, bracken.Stalking, bracken.Attacking, false)) return Fail("stealth spoke while stalking");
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
