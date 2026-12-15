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
            DiagnosticsText.Want("ErrorsOnly", 16, "ordinary Info log")) Fail("targeted gameplay telemetry");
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
        Console.WriteLine(path);
    }

    static void Fail(string message)
    {
        Console.Error.WriteLine(message);
        Environment.Exit(1);
    }
}
