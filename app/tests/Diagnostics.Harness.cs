using System;
using System.IO;
using CEGACompany;

static class DiagnosticsHarness
{
    static void Main(string[] args)
    {
        string root = args[0];
        if (!DiagnosticsText.Keep("ErrorsOnly", 2) || DiagnosticsText.Keep("ErrorsOnly", 16)) Fail("error filter");
        if (!DiagnosticsText.Want("ErrorsOnly", 16, "NetworkPrefab map snapshot: phase=landing") || DiagnosticsText.Want("Off", 2, "NetworkPrefab map snapshot")) Fail("prefab snapshot");
        if (!DiagnosticsText.Want("ErrorsOnly", 16, "CEGA telemetry: bodycam target=mimic") ||
            DiagnosticsText.Want("Off", 16, "CEGA telemetry: bodycam target=mimic") ||
            DiagnosticsText.Want("ErrorsOnly", 16, "ordinary Info log") ||
            !DiagnosticsText.Want("ErrorsOnly", 16, "CEGA outcome: Mimic.VoiceSelected op=voice-1 stage=selected")) Fail("targeted gameplay telemetry");
        string eventType;
        string detail;
        if (!DiagnosticsText.Want("ErrorsOnly", 16, "CEGA outcome: Shlyopok.Result op=maxwell-1 stage=applied action=maxwell_visual reasonCode=ready")
            || !DiagnosticsText.Outcome("CEGA outcome: Shlyopok.Result op=maxwell-2 stage=rejected action=maxwell_visual reasonCode=mesh_missing", out eventType, out detail)
            || eventType != "Shlyopok.Result" || !detail.Contains("\"reasonCode\":\"mesh_missing\"")
            || !DiagnosticsText.Outcome("CEGA outcome: Shlyopok.Result op=scan-1 stage=assigned action=scan_font reasonCode=ready", out eventType, out detail)
            || eventType != "Shlyopok.Result" || !detail.Contains("\"action\":\"scan_font\"")) Fail("shlyopok outcome");
        if (!DiagnosticsText.Outcome("CEGA outcome: SoloAdmin.SpawnResult op=admin-1 stage=finished action=loot reasonCode=created", out eventType, out detail)
            || eventType != "SoloAdmin.SpawnResult" || !detail.Contains("\"action\":\"loot\"")
            || !detail.Contains("\"reasonCode\":\"created\"")
            || !DiagnosticsText.Want("ErrorsOnly", 16, "CEGA outcome: SoloAdmin.ModeResult op=admin-2 stage=applied action=god reasonCode=disabled"))
            Fail("solo admin outcomes");
        if (!DiagnosticsText.Outcome("CEGA outcome: Enemy.SpawnRejected op=vent-9 stage=receive reason=index_out_of_range enemyIndex=9 enemyCount=3 authority=client", out eventType, out detail)
            || eventType != "Enemy.SpawnRejected" || !detail.Contains("\"enemyIndex\":9") || !detail.Contains("\"enemyCount\":3")) Fail("enemy spawn diagnostics");
        if (!DiagnosticsText.Want("ErrorsOnly", 16, "CEGA outcome: Enemy.SpawnRejected op=spawn-2 stage=spawn reason=exception enemyIndex=2 exceptionKind=NullReferenceException")) Fail("spawn outcome upload");
        if (!DiagnosticsText.Outcome("CEGA outcome: Facility.Layout op=layout stage=connected tiles=62 connectionsBefore=61 connectionsAfter=66 deadEndsBefore=11 deadEndsAfter=7", out eventType, out detail)
            || !detail.Contains("\"deadEndsAfter\":7") || !detail.Contains("\"tiles\":62")) Fail("facility outcome");
        if (!DiagnosticsText.Outcome("CEGA outcome: Facility.Branches op=layout stage=planned branchesBefore=12 branchesAfter=9", out eventType, out detail)
            || !detail.Contains("\"branchesAfter\":9")) Fail("branch outcome");
        if (!DiagnosticsText.Outcome("CEGA outcome: Enemy.OpeningWave op=vents stage=scheduled rolledTime=10 spawnTime=45", out eventType, out detail)
            || !detail.Contains("\"spawnTime\":45")) Fail("opening wave");
        if (!DiagnosticsText.Outcome("CEGA outcome: Enemy.WavePlan op=vents stage=planned reason=high_risk enemyCount=4 threats=2 closePairs=0 threatGap=20", out eventType, out detail)
            || !detail.Contains("\"threatGap\":20") || !detail.Contains("\"threats\":2")) Fail("S-rank wave");
        if (!DiagnosticsText.Outcome("CEGA outcome: Facility.Layout op=layout stage=connected reason=geometry loopsBefore=1 loopsAfter=3", out eventType, out detail)
            || !detail.Contains("\"loopsAfter\":3")) Fail("facility loops");
        if (!DiagnosticsText.Outcome("CEGA outcome: Stress.Window op=stress stage=sample stress=0.25 stressStage=1 shocks=1", out eventType, out detail)
            || !detail.Contains("\"stress\":0.25")) Fail("stress sample");
        if (!DiagnosticsText.Outcome("CEGA outcome: Bracken.Binding op=b-42-1 stage=AddBindingsClientRpc actorRef=bracken-42 playerRef=player-1 bound=true authority=client held=false", out eventType, out detail)
            || eventType != "Bracken.Binding" || !detail.Contains("\"bound\":true") || !detail.Contains("\"held\":false")) Fail("bracken binding");
        if (!DiagnosticsText.Outcome("CEGA outcome: Bracken.DragSample op=b-42-1 stage=position_observed playerPos=1.0:-2.0:3.0 brackenPos=2.0:-2.0:3.0 distance=1.00 dead=false", out eventType, out detail)
            || !detail.Contains("\"distance\":1.00") || !detail.Contains("\"dead\":false") || !DiagnosticsText.Want("ErrorsOnly", 16, "CEGA outcome: Bracken.DragSample op=b-42-1 stage=position_observed")) Fail("bracken movement");
        if (!DiagnosticsText.Outcome("CEGA outcome: Bracken.NetworkWarning op=b-42-1 stage=network_transform reasonCode=recent_unattributed stackMatch=false", out eventType, out detail)
            || !detail.Contains("\"stackMatch\":false")) Fail("bracken warning attribution");
        if (!DiagnosticsText.Outcome("CEGA outcome: Uncanny.BaitSent op=bait-42 stage=sent sound=DoorOpen profile=Masked", out eventType, out detail)
            || eventType != "Uncanny.BaitSent" || detail.IndexOf("\"operationId\":\"bait-42\"") < 0) Fail("bait sent outcome");
        if (!DiagnosticsText.Outcome("CEGA outcome: Uncanny.BaitReceived op=bait-42 stage=received sound=DoorOpen profile=Masked", out eventType, out detail)
            || eventType != "Uncanny.BaitReceived") Fail("bait received outcome");
        if (!DiagnosticsText.Outcome("CEGA outcome: Mimic.VoiceSelected op=voice-1 stage=selected", out eventType, out detail) || eventType != "Mimic.VoiceSelected" || detail.IndexOf("\"operationId\":\"voice-1\"") < 0) Fail("outcome event");
        if (DiagnosticsText.Want("ErrorsOnly", 16, "CEGA outcome: Not.Allowed op=x stage=selected")) Fail("unknown outcome admitted");
        if (DiagnosticsText.Outcome("CEGA outcome: Bad<Name op=x", out eventType, out detail)) Fail("unsafe outcome");
        if (DiagnosticsText.Outcome("CEGA outcome: Mimic.VoiceSelected op=76561198000000000 stage=selected", out eventType, out detail) && detail.IndexOf("7656") >= 0) Fail("steam id kept");
        if (!DiagnosticsText.Outcome("CEGA outcome: Mimic.MemoryApplied op=mem-1 stage=applied act=pause", out eventType, out detail) || detail.IndexOf("\"action\":\"pause\"") < 0) Fail("action alias");
        if (DiagnosticsText.Outcome("CEGA outcome: Mimic.MemoryApplied op=mem-1 stage=applied reason=x reasonCode=y", out eventType, out detail)) Fail("memory alias conflict");
        if (!DiagnosticsText.Outcome("CEGA outcome: Mimic.MemorySelected op=memory-7 stage=selected act=crouch reason=eligible donorRef=d-2 actorRef=a-3 profileRevision=12", out eventType, out detail)
            || !detail.Contains("\"profileRevision\":12") || !detail.Contains("\"reasonCode\":\"eligible\"")) Fail("memory typed fields");
        if (!DiagnosticsText.Outcome("CEGA outcome: BodyCam.RecoverResult op=cam-42 stage=rendered reason=hdrp_callback trigger=death revision=7 terminal=true", out eventType, out detail) || detail.IndexOf("\"trigger\":\"death\"") < 0 || detail.IndexOf("\"revision\":7") < 0 || detail.IndexOf("\"terminal\":true") < 0) Fail("bodycam trigger dropped");
        if (!DiagnosticsText.Outcome("CEGA outcome: Baboon.VoiceWindow op=baboon-window stage=aggregate attempts=2 pack=1", out eventType, out detail) || detail.IndexOf("\"attempts\":2") < 0) Fail("numeric attempts");
        if (DiagnosticsText.Outcome("CEGA outcome: Mimic.VoiceSelected op=voice-1 op=voice-2 stage=selected", out eventType, out detail)) Fail("duplicate op");
        if (!DiagnosticsText.Outcome("CEGA outcome: Baboon.VoiceWindow op=baboon-window stage=aggregate attempts=001", out eventType, out detail) || detail.IndexOf("\"attempts\":001") >= 0 || detail.IndexOf("\"attempts\":\"001\"") < 0) Fail("leading zero");
        if (DiagnosticsText.Clean("https://example/x?token=secret&x=1").Contains("secret")) Fail("url secret");
        if (!DiagnosticsText.Keep("DiagnosticSession", 4) || DiagnosticsText.Keep("Off", 2)) Fail("mode filter");
        string cleaned = DiagnosticsText.Clean(@"C:\Users\Alex\secret Bearer abcdefghijklmnop");
        if (cleaned.Contains("Alex") || cleaned.Contains("abcdefghijklmnop") || !cleaned.Contains("player")) Fail("sanitizer");
        if (DiagnosticsText.Clean("BEGIN OPENSSH PRIVATE KEY") != "[redacted key]") Fail("key redaction");
        if (DiagnosticsText.CanUpload("http://203.0.113.10/logs") || !DiagnosticsText.CanUpload("https://diagnostics.example/logs")) Fail("endpoint policy");
        if (DiagnosticsText.CanUpload("") || !DiagnosticsText.CanUpload("http://127.0.0.1:8787")) Fail("local endpoint");

        DiagnosticsOutbox outbox = new DiagnosticsOutbox(root, "session-00123456", "peer-00123456");
        outbox.Role = "host";
        outbox.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = @"C:\Users\Alex\BepInEx\error", Utc = "2026-12-14T00:00:00Z" });
        outbox.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = "again", Utc = "2026-12-14T00:00:01Z" });
        string path = outbox.Flush();
        if (path == null || !File.Exists(path) || outbox.Pending != 0) Fail("flush");
        string body = File.ReadAllText(path);
        if (body.Contains("Alex") || !body.Contains("player") || !body.Contains("session-00123456")) Fail("batch contents");
        if (outbox.Flush() != null) Fail("empty flush");
        outbox.UseRound(42);
        if (outbox.SessionId != "round-42-" + outbox.PeerId.Substring(outbox.PeerId.Length - 12)) Fail("round id");
        DiagnosticEvent state = new DiagnosticEvent { Level = "State", Source = "World", Message = "phase=orbit moon=Company seed=42 players=1" };
        if (!outbox.AddState(state) || outbox.AddState(state) || outbox.Pending != 1) Fail("state dedupe");
        outbox.UseSession("lobby-123456789");
        if (outbox.SessionId != "lobby-123456789") Fail("shared lobby");
        if (outbox.Flush() == null || outbox.Pending != 0) Fail("previous session flush");
        for (int i = 0; i < 160; i++) outbox.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = "n" + i, Utc = "2026-12-14T00:00:02Z" });
        string chunk = outbox.Flush();
        if (chunk == null || outbox.Pending == 0 || outbox.Pending > 20) Fail("batch split");
        DiagnosticEvent remainder = new DiagnosticEvent { EventId = "event-same", Repeats = 125 };
        DiagnosticsOutbox.KeepRemainder(remainder, 100);
        if (remainder.Repeats != 25 || remainder.EventId == "event-same") Fail("repeat remainder kept the delivered id");
        DiagnosticsOutbox repeats = new DiagnosticsOutbox(root, "session-00999999", "peer-00999999");
        for (int i = 0; i < 100; i++) repeats.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = "same-fault", Utc = "2026-12-14T00:00:03Z" });
        string firstBatch = repeats.Flush();
        for (int i = 0; i < 25; i++) repeats.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = "same-fault", Utc = "2026-12-14T00:00:04Z" });
        string secondBatch = repeats.Flush();
        string firstText = File.ReadAllText(firstBatch);
        string secondText = File.ReadAllText(secondBatch);
        if (!firstText.Contains("\"repeats\":100") || !secondText.Contains("\"repeats\":25")) Fail("repeat batches did not split 100 and 25");
        int idAt = firstText.IndexOf("event-", StringComparison.Ordinal);
        if (idAt < 0 || idAt + 38 > firstText.Length) Fail("first repeat batch has no event id");
        string deliveredId = firstText.Substring(idAt, 38);
        if (secondText.IndexOf(deliveredId, StringComparison.Ordinal) >= 0) Fail("repeat batches reused one event id");
        DiagnosticsOutbox phases = new DiagnosticsOutbox(root, "session-00888888", "peer-00888888");
        phases.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = "same-fault", Phase = "Lobby", Role = "host", Moon = "A", Seed = 1 });
        phases.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = "same-fault", Phase = "Landing", Role = "host", Moon = "A", Seed = 1 });
        if (phases.Pending != 2) Fail("different phases were merged");
        phases.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = "same-fault", Phase = "Landing", Role = "host", Moon = "A", Seed = 1 });
        if (phases.Pending != 2) Fail("the same context did not merge");
        FrameTimeCollector frames = new FrameTimeCollector();
        for (int i = 0; i < 60; i++) frames.Add(1f / 60f);
        FrameWindow window = frames.Take();
        if (!window.Valid || window.Fps < 59 || window.Fps > 61 || window.Samples != 60) Fail("uniform frame window");
        frames.Add(float.NaN);
        frames.Add(0f);
        frames.Add(-1f);
        FrameWindow rejected = frames.Take();
        if (rejected.Valid || rejected.Filtered != 3) Fail("invalid frame times entered the window");
        FrameWindow none = new FrameTimeCollector().Take();
        if (none.Valid || PerformanceFormat.Text(none, new MemoryReading()).IndexOf("fps=0", StringComparison.Ordinal) >= 0) Fail("an empty window was reported as 0 fps");
        if (PerformanceFormat.Mib(5L * 1024L * 1024L * 1024L) != "5120") Fail("a large working set overflowed");
        MemoryReading missing = new MemoryReading();
        if (PerformanceFormat.Text(none, missing).IndexOf("ram=unavailable", StringComparison.Ordinal) < 0) Fail("missing memory was reported as zero");
        string sessionRoot = Path.Combine(root, "session-file");
        Directory.CreateDirectory(sessionRoot);
        DiagnosticsOutbox stable = new DiagnosticsOutbox(sessionRoot, "session-00777777", "peer-00777777");
        for (int i = 0; i < 1000; i++) stable.UseRound(7);
        stable.WaitForSessionFile(2000);
        if (stable.SessionWrites != 1) Fail("stable session rewrote its id");
        string savedId = File.ReadAllText(Path.Combine(sessionRoot, "session-id")).Trim();
        if (savedId != stable.SessionId) Fail("session file did not keep the latest id");
        SessionFilePublisher.BlockWrites = true;
        DiagnosticsOutbox blocked = new DiagnosticsOutbox(Path.Combine(root, "session-blocked"), "session-00666666", "peer-00666666");
        int started = Environment.TickCount;
        blocked.UseSession("lobby-blocked1");
        if (unchecked(Environment.TickCount - started) > 200) Fail("session publish waited for disk");
        SessionFilePublisher.BlockWrites = false;
        ContextShot shot = new ContextShot { Moon = "74 Solace", Seed = 22077360, Area = "unknown", Status = "partial" };
        ContextShot frozen = shot.Copy();
        shot.Moon = "March";
        shot.Seed = 1;
        if (frozen.Moon != "74 Solace" || frozen.Seed != 22077360) Fail("context snapshot mixed two rounds");
        if (LogContract.StackStatus("") != "not_provided" || LogContract.StackStatus("at Game.Update") != "provided") Fail("stack status");
        if (LogContract.MeshName("RuntimeNavMeshBuilder: Source mesh AirFilterThing is skipped because it does not allow read access") != "AirFilterThing") Fail("mesh name");
        string one = LogContract.Fingerprint("NavMesh.UnreadableMesh", "Source mesh Cylinder.002 is skipped", "at Builder.Collect");
        string two = LogContract.Fingerprint("NavMesh.UnreadableMesh", "Source mesh Cylinder.003 is skipped", "at Builder.Collect");
        string wrapped = LogContract.Fingerprint("NavMesh.UnreadableMesh", "Source mesh Cylinder.002 is skipped", "wrapper dynamic-method Other");
        if (one == two || one == wrapped) Fail("fingerprint collapsed different meshes or methods");
        if (LogContract.Bound(new string('{', 1) + new string('x', 30000)).IndexOf("truncatedFields", StringComparison.Ordinal) < 0) Fail("oversized detail stayed intact");
        string secret = DiagnosticsText.Clean("player ada@example.com token at 203.0.113.9 steam 76561197960287930 <script>");
        if (secret.IndexOf("ada@") >= 0 || secret.IndexOf("203.0.113.9") >= 0 || secret.IndexOf("765611") >= 0 || secret.IndexOf("<script>") >= 0) Fail("secret remained");
        DiagnosticsOutbox meshes = new DiagnosticsOutbox(Path.Combine(root, "meshes"), "session-00999999", "peer-00999999");
        string nav = "RuntimeNavMeshBuilder: Source mesh AirFilterThing is skipped because it does not allow read access";
        meshes.Add(new DiagnosticEvent { Level = "Error", Source = "Unity Log", Message = nav, Utc = "2026-12-15T09:32:22.538Z", ObjectKey = "ship/filter-a" });
        meshes.Add(new DiagnosticEvent { Level = "Error", Source = "Unity Log", Message = nav, Utc = "2026-12-15T09:32:22.538Z", ObjectKey = "ship/filter-b" });
        meshes.Add(new DiagnosticEvent { Level = "Error", Source = "Unity Log", Message = nav, Utc = "2026-12-15T09:32:22.538Z", ObjectKey = "ship/filter-a" });
        if (meshes.Pending != 2) Fail("same mesh on two objects was merged");
        string navBatch = File.ReadAllText(meshes.Flush());
        if (navBatch.IndexOf("NavMesh.UnreadableMesh", StringComparison.Ordinal) < 0 || navBatch.IndexOf("source_skipped", StringComparison.Ordinal) < 0 || navBatch.IndexOf("\"isReadable\":null", StringComparison.Ordinal) < 0) Fail("navmesh fallback detail missing");
        DiagnosticsOutbox storm = new DiagnosticsOutbox(Path.Combine(root, "storm"), "session-00888888", "peer-00888888");
        for (int i = 0; i < 10000; i++) storm.Add(new DiagnosticEvent { Level = "Error", Source = "Game", Message = "unique " + i.ToString(), Utc = "2026-12-15T00:00:00Z" });
        if (storm.Pending > 2000) Fail("error storm grew past the queue");
        DiagnosticsOutbox produced = new DiagnosticsOutbox(root, "session-000113", "peer-00001");
        produced.ProductVersion = "1.113";
        string[] lines = {
            "CEGA outcome: Bracken.Binding op=b-42-1 stage=AddBindingsClientRpc bound=true authority=client held=false",
            "CEGA outcome: Bracken.DragSample op=b-42-1 stage=position_observed playerPos=1.0:-2.0:3.0 brackenPos=2.0:-2.0:3.0 distance=1.00 dead=false",
            "CEGA outcome: Bracken.NetworkWarning op=b-42-1 stage=network_transform reasonCode=recent_unattributed stackMatch=false",
            "CEGA outcome: Mimic.MemorySelected op=memory-7 stage=selected act=crouch reason=eligible donorRef=d-2 actorRef=a-3 profileRevision=12",
            "CEGA outcome: Mimic.MemoryApplied op=memory-7 stage=applied act=crouch reason=readback donorRef=d-2 actorRef=a-3 profileRevision=12",
            "CEGA outcome: BodyCam.RecoverResult op=cam-42 stage=rendered reason=hdrp_callback trigger=death revision=7 terminal=true",
            "CEGA outcome: Horror.Started op=horror-r7-42 stage=started reason=audio effect=Footsteps sourceKind=footsteps plannedPulses=4 actualPulses=1",
            "CEGA outcome: Horror.Ended op=horror-r7-42 stage=ended reason=sequence_submitted effect=Footsteps sourceKind=footsteps plannedPulses=4 actualPulses=4",
            "CEGA outcome: Horror.Ended op=horror-r7-43 stage=ended reason=cancelled effect=Run sourceKind=footsteps plannedPulses=5 actualPulses=2",
            "CEGA outcome: Horror.Started op=horror-r7-44 stage=started reason=audio effect=Door sourceKind=door plannedPulses=1 actualPulses=1",
            "CEGA outcome: Horror.Started op=horror-r7-45 stage=started reason=audio effect=Meow sourceKind=meow plannedPulses=1 actualPulses=1",
            "CEGA outcome: Horror.Rejected op=horror-asset stage=asset reason=resource_unavailable effect=GirlLaugh sourceKind=girl_laugh",
            "CEGA outcome: Fear.StateChanged op=fear-stage stage=changed reason=threshold previousState=0 currentState=1",
            "CEGA outcome: Baboon.MovementResult op=baboon-route stage=no_progress reason=no_movement",
            "CEGA outcome: Uncanny.BaitPlayStarted op=bait-1 stage=started sound=Meow",
            "CEGA outcome: Carry.PriceResult op=carry-9 stage=failed reason=price_mismatch price=3",
            "CEGA outcome: Horror.Started op=horror-lease stage=done plannedPulses=4 actualPulses=4 completed=1 cancelled=0 expired=0 poolCapacity=4 held=0 free=4",
            "CEGA outcome: Mimic.VoiceRejected op=voice-7 stage=failed reason=stale_epoch packetEpoch=1 currentEpoch=2",
            VoicePolicy.VoicePlayback.Line(VoicePolicy.VoicePlayback.Prepare(Wave(0.2f, 8000), 8000, 1f, true, false, true, true), "voice-match"),
            HorrorScale.FearLine(HorrorScale.MoodReading.FromRange(0f, 0f, 1f)),
            HorrorScale.IntensityLine(HorrorScale.IntensityResult.From(HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.PackageMissing), HorrorScale.MoodReading.Unknown(HorrorScale.MoodStatus.MemberMissing)), 4, 4, 0),
            MoodWindow()
        };
        for (int i = 0; i < lines.Length; i++)
        {
            string producedType;
            string producedDetail;
            if (!DiagnosticsText.Outcome(lines[i], out producedType, out producedDetail)) Fail("producer line");
            produced.Add(new DiagnosticEvent { Level = "Info", Source = "CEGA", Message = lines[i], Utc = "2026-12-16T00:00:00Z", SchemaVersion = 2, EventType = producedType, Detail = producedDetail });
        }
        string producedBatch = produced.Flush();
        string producedText = producedBatch == null ? "" : File.ReadAllText(producedBatch);
        if (producedBatch == null || producedText.IndexOf("price_mismatch", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"plannedPulses\":4", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"actualPulses\":4", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"sourceKind\":\"footsteps\"", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"sourceKind\":\"meow\"", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"sourceKind\":\"girl_laugh\"", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"effect\":\"Door\"", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"previousState\":0", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"packetEpoch\":1", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"currentEpoch\":2", StringComparison.Ordinal) < 0 || producedText.IndexOf("\"requestedBoostDb\":1", StringComparison.Ordinal) < 0) Fail("producer batch");
        File.Copy(producedBatch, Path.Combine(root, "producer-batch.json"), true);
        Console.WriteLine(path);
    }

    static string MoodWindow()
    {
        MoodSampler sampler = new MoodSampler();
        sampler.StartEpoch(0);
        string[] moodOut = new string[24];
        float[] fear = { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f, 0.8f };
        float[] insanity = { 10f, 30f, 50f, 70f, 90f, 80f };
        int[] seconds = { 0, 3, 6, 9, 12, 15 };
        for (int i = 0; i < seconds.Length; i++)
        {
            MoodSample sample = new MoodSample();
            sample.RoundGeneration = 1;
            sample.FearValid = true;
            sample.FearStatus = HorrorScale.MoodStatus.Ready;
            sample.FearRaw = fear[i];
            sample.FearNormalized = fear[i];
            sample.InsanityValid = true;
            sample.InsanityStatus = HorrorScale.MoodStatus.Ready;
            sample.InsanityRaw = insanity[i];
            sample.InsanityNormalized = insanity[i] / 100f;
            sample.Intensity = 0.75f * sample.InsanityNormalized + 0.25f * fear[i];
            sample.IntensityLevel = HorrorScale.Level(sample.Intensity);
            sampler.Service(seconds[i] * 1000L, true, sample, true, moodOut, false);
        }
        return sampler.LastCoverage;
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

    static float[] Tone(float amplitude, int count)
    {
        float[] pcm = new float[count];
        for (int i = 0; i < pcm.Length; i++) pcm[i] = amplitude;
        return pcm;
    }

    static void Fail(string message)
    {
        Console.Error.WriteLine(message);
        Environment.Exit(1);
    }
}
