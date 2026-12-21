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
            float slime = VoicePolicy.AdjustVoiceInterval("Slime", 0f, true, 27.27f, 63.64f);
            float social = VoicePolicy.AdjustVoiceInterval("Social", 0f, true, 27.27f, 63.64f);
            float stealth = VoicePolicy.AdjustVoiceInterval("Stealth", 0f, true, 27.27f, 63.64f);
            if (slime == social || social == stealth || slime == stealth) return Fail("creatures shared one interval");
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
            VoicePolicy.VoiceAdmission gate = new VoicePolicy.VoiceAdmission();
            if (!gate.Admit(1, 1, 0, true) || gate.Admit(2, 1, 10, true)) return Fail("a second callback took the live lease");
            gate.Release(1);
            if (!gate.Admit(2, 1, 10, true)) return Fail("the creature inside the callback was still queued");
            if (gate.Admit(1, 1, 20, false)) return Fail("a dead creature kept the lease");
            if (!gate.Admit(2, 1, 30, true)) return Fail("a dead registration blocked the living speaker");
            if (VoicePolicy.SampleFailure(false, false, true, false, true) != "library_empty") return Fail("empty mimic library");
            if (VoicePolicy.SampleFailure(false, false, true, true, false) != "native_sample_missing") return Fail("ordinary mob sample");
            if (VoicePolicy.SampleFailure(true, true, false, true, true) != "donor_mismatch") return Fail("donor");
            if (VoicePolicy.RetrySeconds("native_sample_missing") < 20f || VoicePolicy.RetrySeconds("fairness") < 8f) return Fail("terminal retry stayed hot");
            if (VoicePolicy.Earlier(40f, 8f) != 8f || VoicePolicy.Earlier(6f, 8f) != 6f) return Fail("retry did not beat the long due");
            int[] ids = { 1, 2, 3 };
            float[] due = { 0f, 0f, 10f };
            if (VoicePolicy.Pick(ids, due, 3, 1f, 1) != 1) return Fail("the same creature was chosen again");
            if (VoicePolicy.SpendsGap("no_sample") || VoicePolicy.SpendsGap("source_missing") || !VoicePolicy.SpendsGap("match")) return Fail("a failed sample spent the gap");
            if (VoicePolicy.ChooseSample(false, true, true, false) != "transient") return Fail("matching original was dropped");
            if (VoicePolicy.ChooseSample(false, true, false, false) != "donor_mismatch") return Fail("foreign donor was kept");
            if (VoicePolicy.ChooseSample(true, true, false, false) != "library") return Fail("library lost to the original");
            float[] quietTone = Wave(0.02f, 8000);
            float[] normalTone = Wave(0.12f, 8000);
            float[] square = Square(0.2f, 8000);
            float squarePeak;
            float squareRms;
            string squareActivity;
            VoicePolicy.VoicePlayback.Analyze(square, 1, 8000, out squarePeak, out squareRms, out squareActivity);
            if (squareActivity == "plausible" || VoicePolicy.VoicePlayback.Prepare(square, 8000, 0f, false, false, true, true).Start) return Fail("a square wave counted as speech");
            if (VoicePolicy.VoicePlayback.Prepare(Tone(0.02f, 8000), 8000, 1f, true, false, true, true).Start) return Fail("constant level counted as speech");
            VoicePolicy.VoicePlayback.Plan host = VoicePolicy.VoicePlayback.Prepare(quietTone, 8000, 0f, true, false, true, true);
            VoicePolicy.VoicePlayback.Plan client = VoicePolicy.VoicePlayback.Prepare(quietTone, 8000, 0f, true, false, true, true);
            VoicePolicy.VoicePlayback.Plan loud = VoicePolicy.VoicePlayback.Prepare(normalTone, 8000, 0f, false, false, true, true);
            if (!host.Start || host.Gain != client.Gain || host.Volume != 1f || loud.Gain != 1f) return Fail("host and client diverged");
            if (Math.Abs((0.02f * host.Gain) / (0.12f * loud.Gain) - (1f / 6f)) > 0.02f) return Fail("levels were equalized");
            VoicePolicy.VoicePlayback.Plan clipped = VoicePolicy.VoicePlayback.Prepare(Wave(0.98f, 8000), 8000, 2f, true, false, true, true);
            if (!clipped.HeadroomLimited || clipped.Gain * 0.98f > 1.001f) return Fail("peak was clipped");
            if (VoicePolicy.VoicePlayback.Prepare(Tone(0f, 8000), 8000, 1f, true, false, true, true).Start) return Fail("silence started");
            if (VoicePolicy.VoicePlayback.Prepare(quietTone, 8000, 1f, true, false, false, true).Reason != "source_missing") return Fail("missing source played");
            string line = VoicePolicy.VoicePlayback.Line(host, "voice-match");
            if (line.IndexOf("referenceVerified=false") < 0 || line.IndexOf("local_spatial") < 0) return Fail("playback route looked verified");
            float[] spiked = Wave(0.2f, 8000);
            spiked[100] = 1f;
            float spikePeak;
            float spikeRms;
            string spikeActivity;
            VoicePolicy.VoicePlayback.Analyze(spiked, 1, 8000, out spikePeak, out spikeRms, out spikeActivity);
            if (spikePeak > 0.5f) return Fail("one sample set the peak");
            VoicePolicy.VoicePlayback.Plan boosted = VoicePolicy.VoicePlayback.Prepare(spiked, 8000, 1f, true, false, true, true);
            if (!boosted.Start || boosted.AppliedBoostDb <= 0f) return Fail("a single peak still blocked the requested boost");
            VoicePolicy.Speech.Reset();
            VoicePolicy.Speech.Touch("Slime");
            VoicePolicy.Speech.Expose("Slime");
            if (VoicePolicy.Speech.Count("Slime", "present") != 0 || VoicePolicy.Speech.Count("Slime", "callbacks") != 1 || VoicePolicy.Speech.Count("Slime", "componentReady") != 0) return Fail("a profile name was treated as a slime component");
            VoicePolicy.Speech.NotePresent("BlobAI", 4);
            VoicePolicy.Speech.NotePresent("BlobAI", 4);
            VoicePolicy.Speech.NotePresent("FlowermanAI", 8);
            VoicePolicy.Speech.Callback("BlobAI");
            VoicePolicy.Speech.Deny("FlowermanAI", "no_sample");
            VoicePolicy.Speech.Start("Slime");
            if (VoicePolicy.Speech.Count("Slime", "present") != 1 || VoicePolicy.Speech.Count("Stealth", "present") != 1 || VoicePolicy.Speech.Count("Slime", "denySample") != 0 || VoicePolicy.Speech.Count("Stealth", "denySample") != 1) return Fail("a denial was charged to the previous creature");
            if (VoicePolicy.Speech.Count("Slime", "completed") != 0 || VoicePolicy.Speech.Count("Slime", "completionUnobserved") != 1 || VoicePolicy.Speech.CountEnemy("BlobAI", "present") != 1 || VoicePolicy.Speech.CountEnemy("BlobAI", "callbacks") != 1) return Fail("speech stages counted a start as completion");
            Console.WriteLine("PASS");
            return 0;
        }

        static float[] Wave(float amplitude, int count)
        {
            float[] pcm = new float[count];
            float span = count < 2 ? 1f : count - 1;
            for (int i = 0; i < pcm.Length; i++)
            {
                float envelope = 0.25f + 0.75f * (i / span);
                pcm[i] = ((i & 1) == 0 ? amplitude : -amplitude) * envelope;
            }
            return pcm;
        }

        static float[] Square(float amplitude, int count)
        {
            float[] pcm = new float[count];
            for (int i = 0; i < pcm.Length; i++) pcm[i] = (i & 1) == 0 ? amplitude : -amplitude;
            return pcm;
        }

        static float[] Tone(float amplitude, int count)
        {
            float[] pcm = new float[count];
            for (int i = 0; i < pcm.Length; i++) pcm[i] = amplitude;
            return pcm;
        }

        static int Fail(string message)
        {
            Console.Error.WriteLine(message);
            return 1;
        }
    }
}
