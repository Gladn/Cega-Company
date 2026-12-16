using System;

namespace CEGACompany
{
    static class VoicePolicyHarness
    {
        static int Main()
        {
            if (VoicePolicy.Profile("FlowermanAI") != "Stealth") return Fail("bracken");
            if (VoicePolicy.Profile("BlobAI") != "Slime") return Fail("slime");
            if (VoicePolicy.Profile("ButlerBeesAI") != "Silent") return Fail("bees");
            if (VoicePolicy.Profile("BaboonBirdAI") != "Social") return Fail("baboon");
            if (VoicePolicy.Profile("MaskedPlayerEnemy") != "Impersonator") return Fail("masked");
            if (VoicePolicy.MayStart("Silent", true, false, false, false)) return Fail("silent spoke");
            if (VoicePolicy.MayStart("Stealth", false, false, false, false)) return Fail("unknown stealth");
            if (!VoicePolicy.MayStart("Stealth", true, false, false, false)) return Fail("idle stealth");
            if (VoicePolicy.MayStart("Stealth", true, true, false, false)) return Fail("stalk");
            if (VoicePolicy.MayStart("Aggressive", true, false, true, false)) return Fail("attack");
            if (VoicePolicy.Gap("Stealth", 0f) != 90f || VoicePolicy.Gap("Stealth", 1f) != 180f) return Fail("stealth gap");
            if (VoicePolicy.Gap("Slime", 0f) != 20f || VoicePolicy.Gap("Slime", 1f) != 45f) return Fail("slime gap");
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
            if (VoicePolicy.Gap("Social", 0f) != 12f || VoicePolicy.Gap("Aggressive", 1f) != 90f) return Fail("other gap");
            if (VoicePolicy.Gap("Impersonator", 0f) != 12f || VoicePolicy.Gap("Neutral", 1f) != 40f) return Fail("audible preset");
            VoicePolicy.VoiceMatch.Result quiet = VoicePolicy.VoiceMatch.Scale(0.02f, 0f, false, true);
            VoicePolicy.VoiceMatch.Result normal = VoicePolicy.VoiceMatch.Scale(0.12f, 0f, false, true);
            if (quiet.Applied != 1f || normal.Applied != 1f || Math.Abs((0.02f * quiet.Applied) / (0.12f * normal.Applied) - (1f / 6f)) > 0.001f) return Fail("levels equalized");
            VoicePolicy.VoiceMatch.Result mimic = VoicePolicy.VoiceMatch.Scale(0.2f, 1f, true, true);
            VoicePolicy.VoiceMatch.Result ordinary = VoicePolicy.VoiceMatch.Scale(0.2f, 1f, false, true);
            if (mimic.Applied <= ordinary.Applied || mimic.HeadroomLimited) return Fail("mimic boost");
            VoicePolicy.VoiceMatch.Result hot = VoicePolicy.VoiceMatch.Scale(0.98f, 2f, true, true);
            if (!hot.HeadroomLimited || hot.Applied * 0.98f > 1.0001f) return Fail("clip");
            VoicePolicy.VoiceMatch.Result idle = VoicePolicy.VoiceMatch.Scale(0.2f, 2f, true, false);
            if (idle.Reason != "no_activity" || idle.Applied != 1f) return Fail("silence boosted");
            if (VoicePolicy.VoiceMatch.Scale(float.NaN, 1f, true, true).Reason != "invalid") return Fail("nan");
            if (VoicePolicy.Profile("PufferAI") != "Neutral" || VoicePolicy.Profile("BlobThing") == "Slime") return Fail("silent boundary");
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
