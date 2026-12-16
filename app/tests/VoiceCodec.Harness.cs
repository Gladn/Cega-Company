using System;
using CEGACompany;

static class VoiceCodecHarness
{
    static int Main()
    {
        VoiceLibrary.Phrase phrase = new VoiceLibrary.Phrase();
        phrase.Id = Guid.NewGuid().ToString("N");
        phrase.PeerId = "peer-00001";
        phrase.Frequency = 16000;
        phrase.CreatedUtc = 10;
        phrase.Pcm = new float[3000];
        phrase.Pcm[0] = 0.5f;
        byte[][] first = VoiceLibrary.PackPhrase(phrase, 3, 42UL, 7);
        byte[][] second = VoiceLibrary.PackPhrase(phrase, 3, 42UL, 8);
        if (first == null || first.Length < 2 || second == null) return Fail("pack");
        if (first[0][0] != 2 || first[1][0] != 2 || first[1].Length < 24) return Fail("version");
        VoiceLibrary.WireClip clip = VoiceLibrary.Unpack(first);
        VoiceLibrary.WireClip other = VoiceLibrary.Unpack(second);
        if (clip == null || clip.PlaybackOp != 7 || clip.Pcm.Length != 3000) return Fail("unpack");
        if (other == null || other.PlaybackOp != 8 || other.Pcm[0] == 0f && clip.Pcm[0] == 0f) return Fail("second op");
        if (clip.Pcm[0] < 0.4f) return Fail("sample");
        byte[] legacy = (byte[])first[0].Clone();
        legacy[0] = 1;
        if (VoiceLibrary.Peek(legacy).Ok) return Fail("legacy accepted");
        byte[] cut = new byte[10];
        Array.Copy(first[0], cut, 10);
        if (VoiceLibrary.Peek(cut).Ok) return Fail("truncated accepted");
        Console.WriteLine("PASS");
        return 0;
    }

    static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 1;
    }
}
