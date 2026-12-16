using System;
using CEGACompany;

static class UncannyHarness
{
    static void Assert(bool condition, string why)
    {
        if (!condition) throw new Exception(why);
    }

    static BaitQuery Ready(EnemyKind kind)
    {
        BaitQuery query = new BaitQuery();
        query.Enabled = true;
        query.Offer = BaitRules.OfferFor(kind, true, true, false);
        query.Distance = 12f;
        query.Now = 200f;
        query.LastOwn = 0f;
        query.LastLobby = 0f;
        query.MeowReady = true;
        query.StepsReady = true;
        query.ItemsReady = true;
        query.Roll = 5;
        return query;
    }

    static void Main()
    {
        Assert(Math.Abs(HorrorScale.Blend(1f, 0f) - 0.75f) < 0.001f, "Blend weights");
        Assert(HorrorScale.Blend(-1f, 0.4f) == 0.4f, "Fear alone");
        Assert(HorrorScale.Blend(0.4f, -1f) == 0.4f, "Insanity alone");
        Assert(HorrorScale.Blend(-1f, -1f) < 0f, "Both meters missing");
        Assert(HorrorScale.Normalize(50f, 0f, 100f, true) == 0.5f, "Insanity percent");
        Assert(HorrorScale.Normalize(0.85f, 0f, 1f, true) == 0.85f, "Fear meter");
        Assert(HorrorScale.Level(0.19f) == 0 && HorrorScale.Level(0.20f) == 1, "Calm and unease");
        HorrorScale.MoodReading zero = HorrorScale.MoodReading.FromRange(0f, 0f, 1f);
        HorrorScale.MoodReading missing = HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.MemberMissing);
        Assert(zero.Valid && zero.Normalized == 0f && !missing.Valid, "Zero fear became missing");
        HorrorScale.IntensityResult unavailable = HorrorScale.IntensityResult.From(missing, missing);
        HorrorScale.IntensityResult calm = HorrorScale.IntensityResult.From(zero, zero);
        Assert(!unavailable.Available && unavailable.Reason == "intensity_unavailable" && calm.Available && calm.Reason == "below_threshold", "Unknown intensity became a low value");
        Assert(HorrorScale.FearLine(zero).Contains("readStatus=Ready") && HorrorScale.FearLine(missing).Contains("MemberMissing"), "Fear status hid the difference");
        Assert(HorrorScale.SlotState(false, false, false, false, false, false, false) == "Missing", "A missing source looked free");
        Assert(HorrorScale.SlotState(true, true, true, false, true, false, false) == "Reserved", "A held slot was freed because it was not yet playing");
        Assert(MimicMemory.Decide(false, false, false, false, true, false, "Unverified") == MemoryPhase.Imitate, "A target alone became an attack");
        Assert(MimicMemory.Decide(false, false, false, false, true, true, "Aggressive") == MemoryPhase.Attack, "Aggressive stopped chasing");
        Assert(HorrorScale.IntensityResult.From(HorrorScale.MoodReading.FromRange(100f, 0f, 100f), HorrorScale.MoodReading.FromRange(0f, 0f, 1f)).Value > 0.7f, "The 75/25 mix changed");
        string[] moodLines = new string[8];
        MoodSampler rising = new MoodSampler();
        string window = "";
        for (int i = 0; i < 8; i++)
        {
            int count = rising.Push(FearPoint(0.1f * (i + 1), 1, false), i == 7 ? 15f : i, i == 7, true, moodLines);
            for (int line = 0; line < count; line++) if (moodLines[line].IndexOf("Horror.IntensityWindow") >= 0) window = moodLines[line];
        }
        Assert(window.IndexOf("fearStart=0.10") >= 0 && window.IndexOf("fearEnd=0.80") >= 0 && window.IndexOf("fearRise=0.70") >= 0, "Fear rise was lost");
        MoodSampler clock = new MoodSampler();
        clock.StartEpoch(0);
        string[] slots = new string[8];
        MoodSample point = FearPoint(0.4f, 1, false);
        foreach (int second in new int[] { 0, 3, 6, 9, 12, 15 }) clock.Service(second * 1000L, true, point, true, slots);
        Assert(clock.LastCoverage.IndexOf("expectedSamples=15") >= 0 && clock.LastCoverage.IndexOf("captured=5") >= 0 && clock.LastCoverage.IndexOf("missed=10") >= 0 && clock.LastCoverage.IndexOf("samplingCoverage=0.3333") >= 0, "Coverage counted callbacks instead of time");
        Assert(clock.Reads == 6, "A later slot copied the same reading");
        MoodSampler zeroSampler = new MoodSampler();
        zeroSampler.Push(FearPoint(0f, 1, false), 0f, false, true, moodLines);
        MoodSample missingSample = FearPoint(0f, 1, false);
        missingSample.FearValid = false;
        missingSample.FearStatus = HorrorScale.MoodStatus.MemberMissing;
        zeroSampler.Push(missingSample, 1f, false, true, moodLines);
        Assert(zeroSampler.Fear.Valid == 1 && zeroSampler.Fear.Has && zeroSampler.Fear.End == 0f && zeroSampler.Fear.Invalid == 1, "Valid zero became unavailable");
        MoodSampler broken = new MoodSampler();
        broken.Push(FearPoint(float.NaN, 1, false), 0f, false, true, moodLines);
        broken.Push(FearPoint(0.5f, 1, false), 1f, false, true, moodLines);
        Assert(broken.Fear.Valid == 1 && Math.Abs(broken.Fear.Sum - 0.5f) < 0.001f, "An invalid sample changed the mean");
        Assert(!MoodSampler.ShouldRead(false, false) && MoodSampler.ShouldRead(false, true), "Telemetry followed the horror switch");
        MoodSampler quietSampler = new MoodSampler();
        Assert(quietSampler.Push(FearPoint(0.4f, 1, false), 0f, false, false, moodLines) == 0 && quietSampler.Fear.End == 0.4f, "Disabled diagnostics still emitted a line");
        MoodSampler rounds = new MoodSampler();
        rounds.Push(FearPoint(0.2f, 1, false), 0f, false, true, moodLines);
        int roundLines = rounds.Push(FearPoint(0.9f, 2, false), 1f, true, true, moodLines);
        string roundWindow = "";
        for (int line = 0; line < roundLines; line++) if (moodLines[line].IndexOf("fearRise=") >= 0) roundWindow = moodLines[line];
        Assert(roundWindow.IndexOf("fearRise=0.00") >= 0, "A new round invented a fear jump");
        MoodSampler levels = new MoodSampler();
        levels.Push(FearPoint(0.1f, 1, false), 0f, false, true, moodLines);
        int levelLines = levels.Push(FearPoint(0.9f, 1, false), 1f, false, true, moodLines);
        int seen = 0;
        for (int line = 0; line < levelLines; line++) if (moodLines[line].IndexOf("Horror.LevelChanged") >= 0) seen++;
        Assert(seen == 4, "Crossing several thresholds emitted " + seen.ToString());
        MoodSampler partial = new MoodSampler();
        partial.Push(FearPoint(0.3f, 1, false), 0f, false, true, moodLines);
        int partialLines = partial.Push(FearPoint(0.4f, 1, false), 4f, true, true, moodLines);
        bool partialWindow = false;
        for (int line = 0; line < partialLines; line++) if (moodLines[line].IndexOf("expectedSamples=2") >= 0) partialWindow = true;
        Assert(partialWindow, "The unfinished round window was dropped");
        for (int i = 0; i < 200; i++) rising.Push(FearPoint(0.2f, 3, false), 20f + i, false, false, moodLines);
        Assert(rising.Expected <= 15, "The aggregator kept more than one window");
        Assert(HorrorScale.Level(0.40f) == 2 && HorrorScale.Level(0.60f) == 3 && HorrorScale.Level(0.80f) == 4, "Upper bands");

        HorrorMoment moment = new HorrorMoment();
        moment.Landed = true;
        moment.RoundActive = true;
        moment.SinceLanding = 61f;
        moment.SinceDamage = -1f;
        Assert(HorrorGates.Allow(moment), "Open corridor");
        moment.OnShip = true;
        Assert(!HorrorGates.Allow(moment), "Ship is quiet");
        moment.OnShip = false;
        moment.SinceLanding = 30f;
        Assert(!HorrorGates.Allow(moment), "First minute");
        moment.SinceLanding = 90f;
        moment.SinceDamage = 4f;
        Assert(!HorrorGates.Allow(moment), "After a hit");
        moment.SinceDamage = -1f;
        moment.UnderAttack = true;
        Assert(!HorrorGates.Allow(moment), "During an attack");
        moment.UnderAttack = false;
        moment.Dead = true;
        Assert(!HorrorGates.Allow(moment), "After death");

        int[] eligible = new int[HorrorEvents.Count];
        Assert(HorrorEvents.Pick(0.10f, 1, true, true, eligible) < 0, "Calm picks nothing");
        int quiet = HorrorEvents.Pick(0.25f, 3, true, true, eligible);
        Assert(quiet >= 0 && !HorrorEvents.Visual(quiet), "Unease is only a sound");
        Assert(!HorrorEvents.Allows(0.50f, HorrorEvents.Monster, true, true), "Monster waits for 60%");
        bool[] ready = new bool[HorrorEvents.Count];
        ready[HorrorEvents.Footsteps] = true;
        ready[HorrorEvents.Shadow] = false;
        int maskedPick = HorrorEvents.PickReady(0.9f, 0, true, true, eligible, ready);
        Assert(maskedPick == HorrorEvents.Footsteps, "Unavailable visuals stay out of the draw");
        Assert(HorrorEvents.SequenceCount(HorrorEvents.Run) == 5 && HorrorEvents.SequenceGap(HorrorEvents.Run) < HorrorEvents.SequenceGap(HorrorEvents.Footsteps), "Run is a faster sequence");
        Assert(HorrorEvents.FailureWait(3) == 15f && HorrorEvents.Gap(4) == 8f, "Failure backoff is separate from the success gap");
        Assert(HorrorEvents.PrivateLayer(1 << 20, 1 << 21) == 20, "A private layer stays off the other camera");
        Assert(HorrorEvents.PrivateLayer(1 << 20, 1 << 20) < 0, "A shared layer is not isolation");
        Assert(!HorrorEvents.ResourceReady(true, false, true), "A mesh without a renderer is not ready");
        Assert(HorrorEvents.MoodRead(true, false, true) == "instance_waiting", "A field without an instance is not a reading");
        Assert(HorrorEvents.MoodRead(true, true, false) == "invalid_value", "NaN is not a zero fear reading");
        MoodBind late = new MoodBind();
        Assert(!late.Tick(true, false, true) && late.Phase == "instance_waiting", "A field without an instance stopped waiting");
        Assert(late.Tick(true, true, true) && late.Phase == "ready", "A late instance did not become readable");
        Assert(!late.Tick(true, true, false) && late.Phase == "invalid_value", "NaN became a zero reading");
        AudioLeaseBook leases = new AudioLeaseBook(2);
        bool[] stepPlaying = new bool[] { true, false };
        bool[] stepPresent = new bool[] { true, true };
        Assert(leases.Reserve(0, 4, 1, 4, false), "The first sequence did not reserve a source");
        Assert(leases.NotePlay(0, 1) && leases.Actual[0] == 1 && leases.Held(0), "The first pulse released the source early");
        Assert(leases.Service(1f, stepPlaying, stepPresent).Completed == 0 && leases.Held(0), "A playing source was freed");
        for (int pulse = 0; pulse < 3; pulse++) Assert(leases.NotePlay(0, 1), "A planned pulse was skipped");
        stepPlaying[0] = false;
        AudioLeaseBook.ServiceResult steps = leases.Service(2f, stepPlaying, stepPresent);
        Assert(steps.Completed == 1 && steps.Actual == 4 && !leases.Held(0), "Four pulses did not return the source");
        AudioLeaseBook pool = new AudioLeaseBook(4);
        bool[] onePlaying = new bool[4];
        bool[] onePresent = new bool[4];
        for (int n = 0; n < 100; n++)
        {
            int slot = -1;
            for (int i = 0; i < 4; i++) if (!pool.Held(i)) { slot = i; break; }
            Assert(slot >= 0 && pool.Reserve(slot, n + 1, 1, 1, false) && pool.NotePlay(slot, 1), "A single sound exhausted the pool");
            for (int i = 0; i < 4; i++) { onePlaying[i] = false; onePresent[i] = true; }
            Assert(pool.Service(n + 1f, onePlaying, onePresent).Completed == 1, "A finished single sound stayed held");
        }
        Assert(pool.FreeCount() == 4, "The pool did not return every source");
        Assert(pool.Reserve(0, 9, 1, 5, false), "A run did not reserve a source");
        for (int pulse = 0; pulse < 5; pulse++) Assert(pool.NotePlay(0, 1), "A run pulse was skipped");
        onePlaying[0] = false;
        Assert(pool.Service(200f, onePlaying, onePresent).Completed == 1 && !pool.Held(0), "Five run pulses stayed reserved");
        Assert(pool.Reserve(0, 8, 1, 2, true) && pool.NotePlay(0, 1), "Double meow did not start");
        onePlaying[0] = true;
        Assert(pool.Service(201f, onePlaying, onePresent).Completed == 0 && pool.Held(0), "The first meow released the source");
        Assert(!pool.NotePlay(0, 2) && pool.NotePlay(0, 1) && pool.Actual[0] == 2, "The second meow ignored generation");
        onePlaying[0] = false;
        Assert(pool.Service(202f, onePlaying, onePresent).Completed == 1 && !pool.Held(0), "Double meow stayed held");
        Assert(pool.Reserve(1, 10, 1, 1, false) && pool.NotePlay(1, 1), "A timed sound did not start");
        pool.Arm(1, 5f);
        onePlaying[1] = true;
        Assert(pool.Service(6f, onePlaying, onePresent).Expired == 1 && !pool.Held(1), "A deadline did not free the source");
        Assert(pool.Reserve(2, 11, 1, 2, false) && pool.NotePlay(2, 1), "A destroyed source did not start");
        onePresent[2] = false;
        onePlaying[2] = false;
        Assert(pool.Service(7f, onePlaying, onePresent).Cancelled == 1 && !pool.Held(2), "A destroyed source stayed reserved");
        Assert(pool.Reserve(3, 12, 1, 4, false) && pool.NotePlay(3, 1), "A cancelled series did not start");
        pool.Cancel(false);
        Assert(!pool.Held(3) && pool.FreeCount() == 4, "Cancellation left a lease held");
        VisibilityPlan overlap = HorrorVisibility.Plan(1 << 20, new int[] { 1 << 20 });
        Assert(overlap.Layer != 20, "An occupied layer was taken from another camera");
        int during = (1 << 5) | (1 << 16) | (1 << 7);
        int restored = HorrorVisibility.RestoreBit(during, 1 << 16);
        Assert((restored & (1 << 7)) != 0 && (restored & (1 << 16)) == 0, "Restoring a CEGA bit cleared another mod");
        int occupied = 0;
        for (int layer = 16; layer < 32; layer++) occupied |= 1 << layer;
        VisibilityPlan blocked = HorrorVisibility.Plan(0, new int[] { occupied });
        Assert(blocked.Layer < 0, "A fully occupied mask was treated as private");
        VisibilityPlan freeLayer = HorrorVisibility.Plan(0, new int[] { 1 << 20 });
        Assert(freeLayer.Layer >= 16 && freeLayer.Layer != 20 && freeLayer.Borrow, "A free layer was not kept for the local camera");
        Assert(HorrorScale.Normalize(float.NaN, 0f, 1f, true) < 0f, "NaN is not a zero reading");
        Assert(HorrorEvents.Allows(0.70f, HorrorEvents.Employee, true, true), "Employee at 70%");
        Assert(!HorrorEvents.Allows(0.70f, HorrorEvents.Vanish, true, true), "Vanish waits for 80%");
        float life = HorrorEvents.Life(HorrorEvents.Shadow, 0);
        Assert(life >= 0.3f && life <= 0.8f, "Shadow lifetime");

        Assert(!PhantomRules.CanAttack, "A phantom cannot attack");
        Assert(PhantomRules.Legal(false, false, false, false, false, false, false), "Empty phantom");
        Assert(!PhantomRules.Legal(true, false, false, false, false, false, false), "No network object");
        Assert(!PhantomRules.Legal(false, true, false, false, false, false, false), "No collider");
        Assert(!PhantomRules.Spot(true, 4f, 0f, true, true), "Too close");
        Assert(!PhantomRules.Spot(true, 8f, 0.9f, true, true), "In front of the camera");
        Assert(PhantomRules.Spot(true, 8f, 0f, true, true), "Peripheral spot");
        Assert(PhantomRules.ItemGone(1.6f, 0.2f, 4f), "Item vanishes on approach");

        BaitQuery masked = Ready(EnemyKind.Masked);
        Assert(BaitRules.Choose(masked) == BaitSound.MeowAlarm || BaitRules.MeowCount(BaitRules.Choose(masked)) > 0, "Masked can meow");
        masked.Roll = 40;
        Assert(BaitRules.Choose(masked) == BaitSound.None, "Most checks stay silent");
        masked.Roll = 6;
        masked.VoiceBusy = true;
        BaitSound voiced = BaitRules.Choose(masked);
        Assert(voiced == BaitSound.Footsteps, "Masked footsteps when the meow is blocked");
        Assert(voiced != BaitSound.Meow && voiced != BaitSound.MeowAlarm && voiced != BaitSound.MeowDouble, "No meow over a voice");
        BaitQuery bracken = Ready(EnemyKind.Bracken);
        bracken.Roll = 40;
        Assert(BaitRules.Choose(bracken) == BaitSound.None, "Bracken does not use footsteps");
        bracken.Roll = 4;
        Assert(BaitRules.MeowCount(BaitRules.Choose(bracken)) > 0, "Bracken can meow");
        BaitQuery coil = Ready(EnemyKind.CoilHead);
        Assert(BaitRules.Choose(coil) == BaitSound.None, "Coil-head stays silent");
        masked = Ready(EnemyKind.Masked);
        masked.Distance = 4f;
        Assert(BaitRules.Choose(masked) == BaitSound.None, "Too close for bait");
        masked.Distance = 12f;
        masked.LastOwn = 190f;
        Assert(BaitRules.Choose(masked) == BaitSound.None, "Own cooldown");
        masked.LastOwn = 0f;
        masked.Active = 1;
        Assert(BaitRules.Choose(masked) == BaitSound.None, "One bait at a time");
        masked.Active = 0;
        masked.UsedThisLanding = 5;
        Assert(BaitRules.Choose(masked) == BaitSound.None, "Five baits in a landing");
        masked.UsedThisLanding = 0;
        masked.Attacking = true;
        Assert(BaitRules.Choose(masked) == BaitSound.None, "No bait while attacking");
        masked.Attacking = false;
        masked.CatNearby = true;
        masked.Roll = 15;
        Assert(BaitRules.MeowCount(BaitRules.Choose(masked)) == 0, "A real cat lowers the meow chance");
        masked.Roll = 5;
        Assert(BaitRules.MeowCount(BaitRules.Choose(masked)) > 0, "A real cat does not remove meows");
        Assert(BaitRules.OfferFor(EnemyKind.Faceless, true, true, false).Live == false, "Other enemies stay off");

        byte[] buffer = new byte[BaitWire.Size];
        BaitWire.Write(buffer, 42, 7, 99UL, (byte)BaitSound.MeowDouble, BaitWire.GapTenths(7));
        int round;
        int eventId;
        ulong objectId;
        byte sound;
        byte gap;
        Assert(BaitWire.Read(buffer, out round, out eventId, out objectId, out sound, out gap), "Bait packet");
        Assert(round == 42 && eventId == 7 && objectId == 99UL && sound == (byte)BaitSound.MeowDouble, "Bait fields");
        float seconds = BaitWire.GapSeconds(gap);
        Assert(seconds >= 0.8f && seconds <= 2f, "Double-meow gap");
        buffer[18] = 0;
        Assert(!BaitWire.Read(buffer, out round, out eventId, out objectId, out sound, out gap), "Rejected packet");

        MemoryBook book = new MemoryBook();
        MemoryProfile host = book.Open(0UL);
        Assert(host != null && book.Find(0UL) == host && book.Open(0UL) == host, "Host id zero owns exactly one profile");
        MemoryProfile profile = book.Open(15UL);
        Assert(book.Open(15UL) == profile, "One profile per session id");
        Assert(MimicMemory.NoteMotion(profile, 1f, 0, 0.5f), "First sample");
        Assert(!MimicMemory.NoteMotion(profile, 1.2f, 0, 0.5f), "Two samples a second");
        Assert(MimicMemory.Choose(profile, 15UL, 15UL, MemoryPhase.Search, true, false, 50f, 1) == MemoryAct.None, "Warmup");
        for (int i = 0; i < 10; i++) MimicMemory.NoteMotion(profile, 10f + i, 3, 0.5f);
        profile.First = 10f;
        profile.Observations = 8;
        profile.Stops = 12;
        profile.Walks = 2;
        Assert(MimicMemory.Choose(profile, 15UL, 16UL, MemoryPhase.Search, true, false, 50f, 1) == MemoryAct.None, "Donor must match the copied player");
        Assert(MimicMemory.Choose(profile, 15UL, 15UL, MemoryPhase.Attack, true, false, 50f, 1) == MemoryAct.None, "Attack wins");
        Assert(MimicMemory.Choose(profile, 15UL, 15UL, MemoryPhase.Chase, true, false, 50f, 1) == MemoryAct.None, "Chase wins");
        Assert(MimicMemory.Choose(profile, 15UL, 15UL, MemoryPhase.PlayerAct, true, false, 50f, 1) == MemoryAct.None, "Existing act wins");
        Assert(MimicMemory.Choose(profile, 15UL, 15UL, MemoryPhase.Search, false, false, 50f, 1) == MemoryAct.None, "Memory switch");
        Assert(MimicMemory.Choose(profile, 15UL, 15UL, MemoryPhase.Search, true, false, 50f, 1) == MemoryAct.Pause, "A player who stops is copied");
        Assert(MimicMemory.NotePoint(profile, 20f, 0f, 0f, 0f), "First point");
        Assert(!MimicMemory.NotePoint(profile, 21f, 1f, 0f, 0f), "Point needs 2.5 metres");
        Assert(MimicMemory.NotePoint(profile, 23f, 4f, 0f, 0f), "Later point");
        MimicMemory.ClearRoutes(profile);
        Assert(profile.Points == 0 && profile.Stops == 12, "A new moon keeps habits and drops the route");
        profile.When[0] = 1f;
        profile.X[0] = 9f;
        profile.Points = 1;
        profile.Write = 1;
        MimicMemory.DropOldPoints(profile, 200f);
        Assert(profile.Points == 0, "Old points expire");
        UncannyStats.Clear();
        UncannyStats.Bait = 2;
        string summary = UncannyStats.Summary();
        Assert(summary.IndexOf("bait=2") >= 0 && summary.IndexOf("steam") < 0, "Diagnostics stay aggregate");
        MemoryBook shelf = new MemoryBook();
        MemoryProfile hostProfile = shelf.Open(0UL);
        Assert(hostProfile != null && shelf.Find(0UL) == hostProfile, "Host zero is a real profile");
        Assert(shelf.Open(0UL) == hostProfile, "Host zero is not opened twice");
        MemoryBook fresh = new MemoryBook();
        Assert(fresh.ReleaseExcept(new ulong[] { 4UL }, 1) == 0, "An empty book frees nothing");
        fresh.Open(4UL);
        fresh.Open(5UL);
        Assert(fresh.ReleaseExcept(new ulong[] { 4UL }, 1) == 1, "A disconnected profile is freed");
        Assert(fresh.Find(4UL) != null && fresh.Find(5UL) == null, "The remaining player keeps the slot");
        shelf.Release(0UL);
        Assert(shelf.Find(0UL) == null, "A released profile is free");
        Assert(shelf.Open(0UL).Observations == 0, "The next connection starts empty");
        ulong[] live = { 0UL };
        ulong[] held = { 4UL };
        Assert(MimicMemory.RetainProfile(0UL, live, 1, held, 1), "A connected host keeps a profile");
        Assert(MimicMemory.RetainProfile(4UL, live, 1, held, 1), "A mimic keeps a dead donor");
        Assert(!MimicMemory.RetainProfile(9UL, live, 1, held, 1), "A disconnected donor keeps a slot");
        Assert(MimicMemory.Choose(hostProfile, 1UL, 2UL, MemoryPhase.Imitate, true, false, 100f, 1) == MemoryAct.None, "Two different donors still applied a habit");
        Console.WriteLine("PASS");
    }

    static MoodSample FearPoint(float raw, int round, bool insanity)
    {
        MoodSample sample = new MoodSample();
        sample.RoundGeneration = round;
        sample.Context = "landed_alive";
        bool invalid = float.IsNaN(raw) || float.IsInfinity(raw);
        sample.FearValid = !invalid;
        sample.FearRaw = invalid ? 0f : raw;
        sample.FearNormalized = invalid ? 0f : raw;
        sample.FearStatus = invalid ? HorrorScale.MoodStatus.InvalidNumber : HorrorScale.MoodStatus.Ready;
        sample.InsanityStatus = insanity ? HorrorScale.MoodStatus.Ready : HorrorScale.MoodStatus.PackageMissing;
        sample.InsanityValid = insanity;
        sample.Intensity = invalid ? -1f : raw;
        sample.IntensityLevel = invalid ? -1 : HorrorScale.Level(raw);
        return sample;
    }
}
