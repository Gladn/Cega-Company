using System;
using System.IO;
using CEGACompany;

static class SessionStatsHarness
{
    static void Main(string[] args)
    {
        string root = args[0];
        SessionStatsArchive archive = new SessionStatsArchive(root, new DateTime(2026, 12, 14, 5, 0, 0, DateTimeKind.Utc));
        string first = "{\"MoonInfo\":{\"Seed\":1},\"Seed\":42,\"note\":\"alpha\"}";
        SessionSaveResult saved = archive.Save(first);
        SessionSaveResult repeated = archive.Save(first);
        if (!repeated.Duplicate || repeated.CreatedNewDay || repeated.Path != saved.Path) Fail("repeated publish created another day");
        if (DayCount(archive.Directory) != 1 || !File.Exists(Path.Combine(archive.Directory, "day-seed-42.json"))) Fail("day id did not follow the top-level seed");
        string summary = File.ReadAllText(Path.Combine(archive.Directory, "run.json"));
        SessionSaveResult changed = archive.Save("{\"Seed\":42,\"note\":\"beta\"}");
        if (changed.Duplicate || changed.CreatedNewDay || DayCount(archive.Directory) != 1) Fail("updated day became a second report");
        archive.Save("{\"Seed\":7,\"note\":\"next\"}");
        File.WriteAllText(Path.Combine(archive.Directory, "run.json"), summary);
        File.WriteAllText(Path.Combine(archive.Directory, "day-seed-42.json.crash.tmp"), "{truncated");
        if (DayCount(archive.Directory) != 2) Fail("a new game day was not stored once");
        SessionRun loaded = SessionStatsArchive.Load(archive.Directory);
        if (loaded.SchemaVersion != 1 || loaded.RunId != archive.RunId || loaded.Days.Count != 2) Fail("saved days were not readable after a crash leftover");
        bool foundBeta = false;
        foreach (SessionDay day in loaded.Days)
        {
            if (day.DayId == "seed-42" && day.Report.IndexOf("beta", StringComparison.Ordinal) >= 0) foundBeta = true;
        }
        if (!foundBeta) Fail("the stored day did not keep the latest report");
        archive.Complete();
        loaded = SessionStatsArchive.Load(archive.Directory);
        if (string.IsNullOrEmpty(loaded.ClosedAtUtc) || loaded.Days.Count != 2) Fail("run summary did not close");

        SessionStatsArchive queued = new SessionStatsArchive(root, new DateTime(2026, 12, 14, 5, 1, 0, DateTimeKind.Utc));
        queued.Enqueue("{\"Seed\":-3,\"note\":\"once\"}");
        queued.Enqueue("{\"Seed\":-3,\"note\":\"once\"}");
        queued.WaitForIdle();
        queued.Complete();
        if (DayCount(queued.Directory) != 1 || !File.Exists(Path.Combine(queued.Directory, "day-seed--3.json"))) Fail("queued repeat created another day");
        string diag = Path.Combine(root, "diagnostics-bind");
        Directory.CreateDirectory(diag);
        File.WriteAllText(Path.Combine(diag, "session-id"), "session-aaaaaaaa");
        SessionStatsArchive.DiagnosticsRootOverride = diag;
        SessionStatsArchive.UploadOverride = true;
        SessionStatsArchive bound = new SessionStatsArchive(root, new DateTime(2026, 12, 14, 6, 0, 0, DateTimeKind.Utc), "1.86");
        File.WriteAllText(Path.Combine(diag, "session-id"), "session-bbbbbbbb");
        bound.Save("{\"Seed\":9,\"note\":\"bound\"}");
        string[] reports = Directory.GetFiles(diag, "report-*.json");
        if (reports.Length != 1) Fail("bound report was not written");
        string reportText = File.ReadAllText(reports[0]);
        if (reportText.IndexOf("\"productVersion\":\"1.86\"", StringComparison.Ordinal) < 0) Fail("report did not keep its installed build version");
        if (reportText.IndexOf("session-aaaaaaaa", StringComparison.Ordinal) < 0 || reportText.IndexOf("session-bbbbbbbb", StringComparison.Ordinal) >= 0) Fail("report did not keep the session captured at run start");
        bound.Save("{\"Seed\":9,\"note\":\"revised\"}");
        string[] revisedFiles = Directory.GetFiles(diag, "report-*.json");
        if (revisedFiles.Length != 1) Fail("a changed report created a second server row");
        string revised = File.ReadAllText(revisedFiles[0]);
        if (revised.IndexOf("\"revision\":2", StringComparison.Ordinal) < 0) Fail("the current day revision was not stored");
        SessionStatsArchive.UploadOverride = false;
        SessionStatsArchive quiet = new SessionStatsArchive(root, new DateTime(2026, 12, 14, 6, 1, 0, DateTimeKind.Utc));
        int before = Directory.GetFiles(diag, "report-*.json").Length;
        quiet.Save("{\"Seed\":11,\"note\":\"local only\"}");
        if (Directory.GetFiles(diag, "report-*.json").Length != before) Fail("disabled upload still created a server report");
        if (!File.Exists(Path.Combine(quiet.Directory, "day-seed-11.json"))) Fail("local stats stopped when upload was off");
        SessionStatsArchive.DiagnosticsRootOverride = null;
        SessionStatsArchive.UploadOverride = null;
        Console.WriteLine(archive.Directory);
    }

    static int DayCount(string directory)
    {
        return Directory.GetFiles(directory, "day-*.json").Length;
    }

    static void Fail(string message)
    {
        Console.Error.WriteLine(message);
        Environment.Exit(1);
    }
}
