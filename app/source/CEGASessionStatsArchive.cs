using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CEGACompany
{
    internal sealed class SessionSaveResult
    {
        internal string Path;
        internal string DayId;
        internal bool CreatedNewDay;
        internal bool Duplicate;
    }

    internal sealed class SessionDay
    {
        internal string DayId;
        internal string ContentHash;
        internal string Report;
        internal string FileName;
        internal int Revision;
    }

    internal sealed class SessionRun
    {
        internal int SchemaVersion;
        internal string RunId;
        internal string ClosedAtUtc;
        internal List<SessionDay> Days = new List<SessionDay>();
    }

    internal sealed class PendingReport
    {
        internal string Report;
        internal string SessionId;
    }

    internal sealed class SessionStatsArchive
    {
        internal const int SchemaVersion = 1;

        readonly string directory;
        readonly string runId;
        readonly string createdAtUtc;
        readonly string productVersion;
        internal static string DiagnosticsRootOverride;
        internal static bool? UploadOverride;
        readonly object gate = new object();
        readonly Queue<PendingReport> pending = new Queue<PendingReport>();
        readonly List<SessionDay> days = new List<SessionDay>();
        bool writing;
        string closedAtUtc;

        internal SessionStatsArchive(string root, DateTime utcNow, string productVersion = "unknown")
        {
            runId = utcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N");
            directory = Path.Combine(root, runId);
            createdAtUtc = utcNow.ToString("o", CultureInfo.InvariantCulture);
            this.productVersion = productVersion;
        }

        internal string Directory { get { return directory; } }
        internal string RunId { get { return runId; } }
        internal Action<Exception> OnError;

        internal void Enqueue(string report)
        {
            Enqueue(report, null);
        }

        internal void Enqueue(string report, string sessionId)
        {
            if (report == null) throw new ArgumentNullException("report");
            PendingReport job = new PendingReport();
            job.Report = new string(report.ToCharArray());
            job.SessionId = sessionId;
            lock (gate)
            {
                pending.Enqueue(job);
                if (writing) return;
                writing = true;
            }
            ThreadPool.QueueUserWorkItem(Drain);
        }

        internal void WaitForIdle()
        {
            lock (gate)
            {
                while (writing) Monitor.Wait(gate);
            }
        }

        internal SessionSaveResult Save(string report)
        {
            return Save(report, null);
        }

        internal SessionSaveResult Save(string report, string sessionId)
        {
            if (report == null) throw new ArgumentNullException("report");
            string copy = new string(report.ToCharArray());
            string dayId = DayIdFor(copy);
            string hash = Sha256Hex(copy);
            lock (gate)
            {
                string fileName = "day-" + dayId + ".json";
                string path = Path.Combine(directory, fileName);
                SessionDay existing = FindDay(dayId);
                if (existing != null && string.Equals(existing.ContentHash, hash, StringComparison.Ordinal))
                {
                    return new SessionSaveResult { Path = path, DayId = dayId, CreatedNewDay = false, Duplicate = true };
                }
                if (existing == null && File.Exists(path))
                {
                    SessionDay stored = TryReadDay(path);
                    if (stored != null && stored.DayId == dayId)
                    {
                        if (string.Equals(stored.ContentHash, hash, StringComparison.Ordinal))
                        {
                            Remember(stored);
                            return new SessionSaveResult { Path = path, DayId = dayId, CreatedNewDay = false, Duplicate = true };
                        }
                        existing = stored;
                    }
                }
                bool created = existing == null && !File.Exists(path);
                int revision = existing == null ? 1 : existing.Revision + 1;
                string savedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                System.IO.Directory.CreateDirectory(directory);
                WriteAtomic(path, DayJson(dayId, hash, savedAt, copy, revision));
                WriteDiagnosticsCopy(dayId, hash, copy, revision, sessionId);
                SessionDay day = new SessionDay { DayId = dayId, ContentHash = hash, Report = copy, FileName = fileName, Revision = revision };
                Remember(day);
                WriteAtomic(Path.Combine(directory, "run.json"), RunJson());
                return new SessionSaveResult { Path = path, DayId = dayId, CreatedNewDay = created, Duplicate = false };
            }
        }

        internal void Complete()
        {
            WaitForIdle();
            lock (gate)
            {
                if (!System.IO.Directory.Exists(directory)) return;
                closedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                WriteAtomic(Path.Combine(directory, "run.json"), RunJson());
            }
        }

        internal static SessionRun Load(string runDirectory)
        {
            DirectoryInfo info = new DirectoryInfo(runDirectory);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Refusing to read a linked stats directory.");
            SessionRun run = new SessionRun { SchemaVersion = SchemaVersion };
            string summary = Path.Combine(runDirectory, "run.json");
            if (File.Exists(summary))
            {
                try { ReadRunHeader(File.ReadAllText(summary, new UTF8Encoding(false)), run); }
                catch (InvalidDataException) { }
            }
            Dictionary<string, SessionDay> byId = new Dictionary<string, SessionDay>(StringComparer.Ordinal);
            foreach (string file in System.IO.Directory.GetFiles(runDirectory, "day-*.json"))
            {
                SessionDay day = TryReadDay(file);
                if (day == null) continue;
                day.FileName = Path.GetFileName(file);
                byId[day.DayId] = day;
            }
            foreach (SessionDay day in byId.Values) run.Days.Add(day);
            run.Days.Sort(delegate(SessionDay left, SessionDay right) { return string.CompareOrdinal(left.FileName, right.FileName); });
            if (run.RunId == null && run.Days.Count > 0)
            {
                SessionDay first = TryReadDay(Path.Combine(runDirectory, run.Days[0].FileName));
                if (first != null) run.RunId = ReadString(File.ReadAllText(Path.Combine(runDirectory, run.Days[0].FileName), new UTF8Encoding(false)), "runId");
            }
            return run;
        }

        void Drain(object state)
        {
            try
            {
                while (true)
                {
                    PendingReport job;
                    lock (gate)
                    {
                        if (pending.Count == 0)
                        {
                            writing = false;
                            Monitor.PulseAll(gate);
                            return;
                        }
                        job = pending.Dequeue();
                    }
                    try { Save(job.Report, job.SessionId); }
                    catch (Exception error)
                    {
                        Action<Exception> reportError = OnError;
                        if (reportError != null) reportError(error);
                    }
                }
            }
            catch (Exception error)
            {
                lock (gate) { writing = false; Monitor.PulseAll(gate); }
                Action<Exception> reportError = OnError;
                if (reportError != null) reportError(error);
            }
        }

        SessionDay FindDay(string dayId)
        {
            for (int i = 0; i < days.Count; i++)
            {
                if (string.Equals(days[i].DayId, dayId, StringComparison.Ordinal)) return days[i];
            }
            return null;
        }

        void Remember(SessionDay day)
        {
            for (int i = 0; i < days.Count; i++)
            {
                if (!string.Equals(days[i].DayId, day.DayId, StringComparison.Ordinal)) continue;
                days[i] = day;
                return;
            }
            days.Add(day);
        }

        string DayJson(string dayId, string hash, string savedAt, string report, int revision)
        {
            return "{\"schemaVersion\":" + SchemaVersion.ToString(CultureInfo.InvariantCulture)
                + ",\"runId\":" + Quote(runId)
                + ",\"dayId\":" + Quote(dayId)
                + ",\"revision\":" + revision.ToString(CultureInfo.InvariantCulture)
                + ",\"contentHash\":" + Quote(hash)
                + ",\"savedAtUtc\":" + Quote(savedAt)
                + ",\"report\":" + Quote(report) + "}";
        }

        string RunJson()
        {
            StringBuilder daysJson = new StringBuilder();
            daysJson.Append('[');
            for (int i = 0; i < days.Count; i++)
            {
                if (i > 0) daysJson.Append(',');
                daysJson.Append("{\"dayId\":").Append(Quote(days[i].DayId))
                    .Append(",\"file\":").Append(Quote(days[i].FileName))
                    .Append(",\"contentHash\":").Append(Quote(days[i].ContentHash)).Append('}');
            }
            daysJson.Append(']');
            string closed = closedAtUtc == null ? "null" : Quote(closedAtUtc);
            return "{\"schemaVersion\":" + SchemaVersion.ToString(CultureInfo.InvariantCulture)
                + ",\"runId\":" + Quote(runId)
                + ",\"createdAtUtc\":" + Quote(createdAtUtc)
                + ",\"updatedAtUtc\":" + Quote(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture))
                + ",\"closedAtUtc\":" + closed
                + ",\"days\":" + daysJson + "}";
        }

        void WriteDiagnosticsCopy(string dayId, string hash, string report, int revision, string sessionId)
        {
            try
            {
                if (!ServerReportsAllowed()) return;
                string session = ValidSession(sessionId);
                if (session == null) session = ReadCurrentSessionFile();
                if (session == null) return;
                string folder = DiagnosticsFolder();
                System.IO.Directory.CreateDirectory(folder);
                string reportId = ReportIdFor(runId, dayId);
                string run = runId.Length <= 80 ? runId : runId.Substring(0, 80);
                string body = "{\"reportId\":" + Quote(reportId)
                    + ",\"sessionId\":" + Quote(session)
                    + ",\"runId\":" + Quote(run)
                    + ",\"dayId\":" + Quote(dayId)
                    + ",\"productVersion\":" + Quote(productVersion)
                    + ",\"revision\":" + revision.ToString(CultureInfo.InvariantCulture)
                    + ",\"contentHash\":" + Quote(hash)
                    + ",\"report\":" + StripPersonal(report) + "}";
                WriteAtomic(Path.Combine(folder, "report-" + reportId + ".r" + revision.ToString(CultureInfo.InvariantCulture) + ".json"), body);
            }
            catch (Exception) { }
        }

        static string ValidSession(string session)
        {
            if (string.IsNullOrEmpty(session) || session.Length < 8 || session.Length > 80) return null;
            if (!Regex.IsMatch(session, "^[A-Za-z0-9-]+$")) return null;
            return session;
        }

        static string ReadCurrentSessionFile()
        {
            try
            {
                string path = Path.Combine(DiagnosticsFolder(), "session-id");
                if (!File.Exists(path)) return null;
                return ValidSession(File.ReadAllText(path).Trim());
            }
            catch (Exception) { return null; }
        }

        static string ReportIdFor(string run, string day)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes((run ?? "") + "|" + (day ?? "")));
                var hex = new StringBuilder(32);
                for (int i = 0; i < 16 && i < bytes.Length; i++) hex.Append(bytes[i].ToString("x2"));
                return "report-" + hex;
            }
        }

        static string CaptureSession(string run)
        {
            return SharedSession(DiagnosticsFolder(), run);
        }

        static bool ServerReportsAllowed()
        {
            if (UploadOverride.HasValue) return UploadOverride.Value;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return false;
            string pref = Path.Combine(local, "CEGA Company", "Preferences.json");
            if (!File.Exists(pref)) return false;
            try
            {
                bool? upload = DiagnosticPreference.ReadUpload(File.ReadAllText(pref));
                return upload == true && DiagnosticPreference.ReadToken(DiagnosticPreference.UploadFolder(local)) != null;
            }
            catch (Exception) { return false; }
        }

        static string DiagnosticsFolder()
        {
            if (!string.IsNullOrEmpty(DiagnosticsRootOverride)) return DiagnosticsRootOverride;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return Path.Combine(Path.GetTempPath(), "CEGA Company", "Diagnostics");
            return DiagnosticPreference.UploadFolder(local);
        }

        static string SharedSession(string folder, string run)
        {
            try
            {
                string path = Path.Combine(folder, "session-id");
                if (File.Exists(path))
                {
                    string shared = File.ReadAllText(path).Trim();
                    if (shared.Length >= 8 && shared.Length <= 80 && Regex.IsMatch(shared, "^[A-Za-z0-9-]+$")) return shared;
                }
            }
            catch (Exception) { }
            return run != null && run.Length <= 80 ? run : (run ?? "").Substring(0, Math.Min(80, (run ?? "").Length));
        }

        static string StripPersonal(string json)
        {
            if (string.IsNullOrEmpty(json)) return "{}";
            StringBuilder output = new StringBuilder(json.Length);
            string lastKey = "";
            int i = 0;
            while (i < json.Length)
            {
                char c = json[i];
                if (c == '"')
                {
                    int start = i++;
                    while (i < json.Length)
                    {
                        if (json[i] == '\\') { i += 2; continue; }
                        if (json[i] == '"') { i++; break; }
                        i++;
                    }
                    string token = json.Substring(start, i - start);
                    int j = i;
                    while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                    bool key = j < json.Length && json[j] == ':';
                    if (key)
                    {
                        lastKey = token.Trim('"').ToLowerInvariant();
                        output.Append(token);
                    }
                    else if (KeepText(lastKey)) output.Append(token);
                    else output.Append("\"\"");
                    continue;
                }
                if (c == '-' || char.IsDigit(c))
                {
                    int start = i;
                    if (json[i] == '-') i++;
                    int digits = 0;
                    while (i < json.Length && char.IsDigit(json[i])) { digits++; i++; }
                    if (i < json.Length && json[i] == '.')
                    {
                        i++;
                        while (i < json.Length && char.IsDigit(json[i])) i++;
                        output.Append(json, start, i - start);
                    }
                    else if (digits >= 16) output.Append('0');
                    else output.Append(json, start, i - start);
                    continue;
                }
                output.Append(c);
                i++;
            }
            return output.ToString();
        }

        static bool KeepText(string key)
        {
            return key == "moon" || key == "weather" || key == "version" || key == "phase"
                || key == "planet" || key == "level" || key == "scene" || key == "difficulty" || key == "cause";
        }

        static string DayIdFor(string report)
        {
            int seed;
            if (TryReadSeed(report, out seed)) return "seed-" + seed.ToString(CultureInfo.InvariantCulture);
            return "hash-" + Sha256Hex(report);
        }

        static bool TryReadSeed(string json, out int seed)
        {
            seed = 0;
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                int depth = 0;
                for (int i = 0; i < json.Length; i++)
                {
                    char c = json[i];
                    if (c != '"')
                    {
                        if (c == '{' || c == '[') depth++;
                        else if ((c == '}' || c == ']') && depth > 0) depth--;
                        continue;
                    }
                    int end;
                    string text = ReadJsonString(json, i, out end);
                    bool topLevel = depth == 1;
                    i = end - 1;
                    if (!topLevel || text != "Seed") continue;
                    int j = end;
                    while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                    if (j >= json.Length || json[j] != ':') continue;
                    j++;
                    while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                    int start = j;
                    if (j < json.Length && json[j] == '-') j++;
                    int digits = j;
                    while (j < json.Length && char.IsDigit(json[j])) j++;
                    if (j == digits) return false;
                    seed = int.Parse(json.Substring(start, j - start), CultureInfo.InvariantCulture);
                    return true;
                }
            }
            catch (InvalidDataException) { return false; }
            catch (OverflowException) { return false; }
            return false;
        }

        static SessionDay TryReadDay(string path)
        {
            try
            {
                string json = File.ReadAllText(path, new UTF8Encoding(false));
                if (ReadInt(json, "schemaVersion") != SchemaVersion) return null;
                int revision = 1;
                try { revision = ReadInt(json, "revision"); }
                catch (InvalidDataException) { revision = 1; }
                if (revision < 1) revision = 1;
                return new SessionDay
                {
                    DayId = ReadString(json, "dayId"),
                    ContentHash = ReadString(json, "contentHash"),
                    Report = ReadString(json, "report"),
                    Revision = revision
                };
            }
            catch (InvalidDataException) { return null; }
            catch (IOException) { return null; }
        }

        static void ReadRunHeader(string json, SessionRun run)
        {
            run.SchemaVersion = ReadInt(json, "schemaVersion");
            run.RunId = ReadString(json, "runId");
            run.ClosedAtUtc = ReadOptionalString(json, "closedAtUtc");
        }

        static void WriteAtomic(string path, string text)
        {
            string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.Write(text);
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(pending, path, null);
                else File.Move(pending, path);
            }
            finally
            {
                if (File.Exists(pending)) File.Delete(pending);
            }
        }

        static string Sha256Hex(string text)
        {
            byte[] hash;
            using (SHA256 algorithm = SHA256.Create()) hash = algorithm.ComputeHash(new UTF8Encoding(false).GetBytes(text));
            StringBuilder builder = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++) builder.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            return builder.ToString();
        }

        static string Quote(string value)
        {
            StringBuilder builder = new StringBuilder(value.Length + 2);
            builder.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\\': builder.Append("\\\\"); break;
                    case '"': builder.Append("\\\""); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < ' ') builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else builder.Append(c);
                        break;
                }
            }
            builder.Append('"');
            return builder.ToString();
        }

        static int FieldAt(string json, string key)
        {
            string marker = "\"" + key + "\":";
            int at = json.IndexOf(marker, StringComparison.Ordinal);
            if (at < 0) throw new InvalidDataException("Missing " + key);
            int i = at + marker.Length;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            if (i >= json.Length) throw new InvalidDataException("Missing " + key);
            return i;
        }

        static int ReadInt(string json, string key)
        {
            int i = FieldAt(json, key);
            int start = i;
            if (json[i] == '-') i++;
            int digits = i;
            while (i < json.Length && char.IsDigit(json[i])) i++;
            if (i == digits) throw new InvalidDataException("Expected number for " + key);
            return int.Parse(json.Substring(start, i - start), CultureInfo.InvariantCulture);
        }

        static string ReadString(string json, string key)
        {
            int end;
            return ReadJsonString(json, FieldAt(json, key), out end);
        }

        static string ReadOptionalString(string json, string key)
        {
            int at = json.IndexOf("\"" + key + "\":", StringComparison.Ordinal);
            if (at < 0) return null;
            int i = FieldAt(json, key);
            if (json.Length - i >= 4 && json.Substring(i, 4) == "null") return null;
            int end;
            return ReadJsonString(json, i, out end);
        }

        static string ReadJsonString(string json, int valueStart, out int end)
        {
            if (valueStart >= json.Length || json[valueStart] != '"') throw new InvalidDataException("Expected string.");
            StringBuilder builder = new StringBuilder();
            bool escape = false;
            for (int i = valueStart + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (escape)
                {
                    switch (c)
                    {
                        case '"':
                        case '\\':
                        case '/': builder.Append(c); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'u':
                            if (i + 4 >= json.Length) throw new InvalidDataException("Bad escape.");
                            builder.Append((char)int.Parse(json.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw new InvalidDataException("Bad escape.");
                    }
                    escape = false;
                    continue;
                }
                if (c == '\\') { escape = true; continue; }
                if (c == '"') { end = i + 1; return builder.ToString(); }
                builder.Append(c);
            }
            end = json.Length;
            throw new InvalidDataException("Unclosed string.");
        }
    }
}
