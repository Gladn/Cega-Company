using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CEGACompany
{
    internal sealed class DiagnosticEvent
    {
        internal string EventId;
        internal int Sequence;
        internal string Level;
        internal string Source;
        internal string Message;
        internal string Utc;
        internal string Role;
        internal string Phase;
        internal string Moon;
        internal int? Seed;
    }

    internal static class DiagnosticsText
    {
        static readonly Regex UserPath = new Regex(@"[A-Za-z]:\\Users\\[^\\]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex HomePath = new Regex(@"/home/[^/\s]+", RegexOptions.Compiled);
        static readonly Regex Bearer = new Regex(@"Bearer\s+[A-Za-z0-9._~+/-]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        internal static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            string text = UserPath.Replace(value, @"C:\Users\player");
            text = HomePath.Replace(text, "/home/player");
            text = Bearer.Replace(text, "Bearer [redacted]");
            if (text.IndexOf("PRIVATE KEY", StringComparison.OrdinalIgnoreCase) >= 0) return "[redacted key]";
            if (text.Length > 2000) text = text.Substring(0, 2000);
            return text;
        }

        internal static bool Keep(string mode, int level)
        {
            if (string.Equals(mode, "Off", StringComparison.OrdinalIgnoreCase)) return false;
            int mask = 1 | 2;
            if (string.Equals(mode, "DiagnosticSession", StringComparison.OrdinalIgnoreCase)) mask |= 4 | 8;
            return (level & mask) != 0;
        }

        internal static bool CanUpload(string endpoint)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(endpoint) || !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out uri)) return false;
            if (uri.Scheme == Uri.UriSchemeHttps) return true;
            return uri.Scheme == Uri.UriSchemeHttp && (uri.Host == "127.0.0.1" || uri.IsLoopback);
        }
    }

    internal sealed class DiagnosticsOutbox
    {
        readonly string directory;
        readonly List<DiagnosticEvent> pending = new List<DiagnosticEvent>();
        readonly object gate = new object();
        int sequence;
        int dropped;
        string lastState;
        internal string SessionId;
        internal string PeerId;
        internal string Role;
        internal string ProductVersion;

        internal DiagnosticsOutbox(string directory, string sessionId, string peerId)
        {
            this.directory = directory;
            SessionId = sessionId;
            PeerId = peerId;
        }

        internal void UseRound(int seed)
        {
            string tail = PeerId != null && PeerId.Length >= 12 ? PeerId.Substring(PeerId.Length - 12) : (PeerId ?? "peer");
            string next = seed == 0 ? "menu-" + tail : "round-" + seed.ToString(CultureInfo.InvariantCulture) + "-" + tail;
            if (next.Length > 80) next = next.Substring(0, 80);
            SessionId = next;
        }

        internal bool AddState(DiagnosticEvent item)
        {
            lock (gate)
            {
                if (item == null || item.Message == lastState) return false;
                lastState = item.Message;
            }
            Add(item);
            return true;
        }

        internal void Add(DiagnosticEvent item)
        {
            lock (gate)
            {
                if (pending.Count >= 2000)
                {
                    dropped++;
                    return;
                }
                sequence++;
                item.Sequence = sequence;
                if (string.IsNullOrEmpty(item.EventId)) item.EventId = "event-" + Guid.NewGuid().ToString("N");
                item.Message = DiagnosticsText.Clean(item.Message);
                item.Source = DiagnosticsText.Clean(item.Source);
                pending.Add(item);
            }
        }

        internal string Flush()
        {
            DiagnosticEvent[] batch;
            int lost;
            lock (gate)
            {
                if (pending.Count == 0) return null;
                batch = pending.ToArray();
                pending.Clear();
                lost = dropped;
                dropped = 0;
            }
            Directory.CreateDirectory(directory);
            string batchId = "batch-" + Guid.NewGuid().ToString("N");
            string path = Path.Combine(directory, batchId + ".json");
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, Build(batchId, batch, lost), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
            Trim();
            return path;
        }

        internal int Pending
        {
            get { lock (gate) return pending.Count; }
        }

        string Build(string batchId, DiagnosticEvent[] batch, int lost)
        {
            StringBuilder json = new StringBuilder();
            json.Append("{\"batchId\":").Append(Quote(batchId))
                .Append(",\"sessionId\":").Append(Quote(SessionId))
                .Append(",\"peerId\":").Append(Quote(PeerId))
                .Append(",\"role\":").Append(Quote(Role ?? ""))
                .Append(",\"productVersion\":").Append(Quote(ProductVersion ?? ""))
                .Append(",\"dropped\":").Append(lost.ToString(CultureInfo.InvariantCulture))
                .Append(",\"events\":[");
            for (int i = 0; i < batch.Length; i++)
            {
                if (i > 0) json.Append(',');
                DiagnosticEvent item = batch[i];
                json.Append("{\"eventId\":").Append(Quote(item.EventId))
                    .Append(",\"sequence\":").Append(item.Sequence.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"level\":").Append(Quote(item.Level ?? ""))
                    .Append(",\"source\":").Append(Quote(item.Source ?? ""))
                    .Append(",\"message\":").Append(Quote(item.Message ?? ""))
                    .Append(",\"utc\":").Append(Quote(item.Utc ?? ""))
                    .Append(",\"role\":").Append(Quote(item.Role ?? Role ?? ""))
                    .Append(",\"phase\":").Append(Quote(item.Phase ?? ""))
                    .Append(",\"moon\":").Append(Quote(item.Moon ?? ""));
                if (item.Seed.HasValue) json.Append(",\"seed\":").Append(item.Seed.Value.ToString(CultureInfo.InvariantCulture));
                json.Append('}');
            }
            json.Append("]}");
            return json.ToString();
        }

        void Trim()
        {
            FileInfo[] files = new DirectoryInfo(directory).GetFiles("batch-*.json");
            long total = 0;
            Array.Sort(files, delegate(FileInfo left, FileInfo right) { return right.LastWriteTimeUtc.CompareTo(left.LastWriteTimeUtc); });
            DateTime cutoff = DateTime.UtcNow.AddDays(-3);
            for (int i = 0; i < files.Length; i++)
            {
                total += files[i].Length;
                if (total > 50L * 1024L * 1024L || files[i].LastWriteTimeUtc < cutoff) files[i].Delete();
            }
        }

        internal static bool Upload(string endpoint, string token, string body)
        {
            if (!DiagnosticsText.CanUpload(endpoint) || string.IsNullOrWhiteSpace(token)) return false;
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(endpoint.Trim().TrimEnd('/') + "/api/v1/diagnostics/batches");
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Timeout = 10000;
            request.Headers[HttpRequestHeader.Authorization] = "Bearer " + token.Trim();
            byte[] bytes = new UTF8Encoding(false).GetBytes(body);
            request.ContentLength = bytes.Length;
            using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            {
                return (int)response.StatusCode >= 200 && (int)response.StatusCode < 300;
            }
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
    }
}
