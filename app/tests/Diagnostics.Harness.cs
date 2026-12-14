using System;
using System.IO;
using CEGACompany;

static class DiagnosticsHarness
{
    static void Main(string[] args)
    {
        string root = args[0];
        if (!DiagnosticsText.Keep("ErrorsOnly", 2) || DiagnosticsText.Keep("ErrorsOnly", 16)) Fail("error filter");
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
        DiagnosticEvent state = new DiagnosticEvent { Level = "State", Source = "World", Message = "phase=orbit moon=Company seed=42 crew=Ada#1@10.0.0.8" };
        if (!outbox.AddState(state) || outbox.AddState(state) || outbox.Pending != 1) Fail("state dedupe");
        Console.WriteLine(path);
    }

    static void Fail(string message)
    {
        Console.Error.WriteLine(message);
        Environment.Exit(1);
    }
}
