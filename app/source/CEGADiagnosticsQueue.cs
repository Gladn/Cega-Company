using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CEGACompany
{
    internal sealed class DiagnosticEvent
    {
        internal string EventId;
        internal string SessionId;
        internal int Sequence;
        internal int Repeats;
        internal string Level;
        internal string Source;
        internal string Message;
        internal string Utc;
        internal string Role;
        internal string Phase;
        internal string Moon;
        internal int? Seed;
        internal string EventType;
        internal string Stack;
        internal string ObjectKey;
        internal string Detail;
        internal int SchemaVersion;
        internal string Scene;
        internal int Frame;
        internal string ContextStatus;
        internal int Bytes;
    }

    internal sealed class DiagnosticsOutbox
    {
        readonly string directory;
        readonly List<DiagnosticEvent> pending = new List<DiagnosticEvent>();
        readonly Dictionary<string, DiagnosticEvent> byContext = new Dictionary<string, DiagnosticEvent>(StringComparer.Ordinal);
        readonly object gate = new object();
        readonly SessionFilePublisher sessions;
        int sequence;
        int dropped;
        int pendingBytes;
        const int ByteBudget = 8 * 1024 * 1024;
        string lastState;
        internal string SessionId;
        internal string PeerId;
        internal string Role;
        internal string Phase;
        internal string Moon;
        internal int? Seed;
        internal string ProductVersion;
        internal string Folder { get { return directory; } }

        internal DiagnosticsOutbox(string directory, string sessionId, string peerId)
        {
            this.directory = directory;
            SessionId = sessionId;
            PeerId = peerId;
            sessions = new SessionFilePublisher(directory);
            DiagnosticSession.Current = sessionId;
        }

        internal int SessionWrites { get { return sessions.Writes; } }

        internal void WaitForSessionFile(int timeoutMs) { sessions.WaitIdle(timeoutMs); }

        internal void UseRound(int seed)
        {
            string tail = PeerId != null && PeerId.Length >= 12 ? PeerId.Substring(PeerId.Length - 12) : (PeerId ?? "peer");
            string next = seed == 0 ? "menu-" + tail : "round-" + seed.ToString(CultureInfo.InvariantCulture) + "-" + tail;
            if (next.Length > 80) next = next.Substring(0, 80);
            PublishSession(next);
        }

        internal void UseSession(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId) || sessionId.Length < 8 || sessionId.Length > 80) return;
            for (int i = 0; i < sessionId.Length; i++)
            {
                char c = sessionId[i];
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';
                if (!ok) return;
            }
            PublishSession(sessionId);
        }

        void PublishSession(string sessionId)
        {
            SessionId = sessionId;
            DiagnosticSession.Current = sessionId;
            sessions.Offer(sessionId);
        }

        internal bool AddState(DiagnosticEvent item)
        {
            if (item == null) return false;
            string key = StateKey(item);
            lock (gate)
            {
                if (key == lastState) return false;
                lastState = key;
            }
            Add(item);
            return true;
        }

        string StateKey(DiagnosticEvent item)
        {
            string session = string.IsNullOrEmpty(item.SessionId) ? SessionId : item.SessionId;
            string role = string.IsNullOrEmpty(item.Role) ? Role : item.Role;
            string phase = string.IsNullOrEmpty(item.Phase) ? Phase : item.Phase;
            string moon = string.IsNullOrEmpty(item.Moon) ? Moon : item.Moon;
            string seed = item.Seed.HasValue ? item.Seed.Value.ToString(CultureInfo.InvariantCulture) : (Seed.HasValue ? Seed.Value.ToString(CultureInfo.InvariantCulture) : "");
            return session + "\n" + role + "\n" + phase + "\n" + moon + "\n" + seed + "\n" + (item.Message ?? "");
        }

        static string ContextKey(DiagnosticEvent item)
        {
            string stack = item.Stack ?? "";
            if (stack.Length > 180) stack = stack.Substring(0, 180);
            return (item.SessionId ?? "") + "\n" + (item.Level ?? "") + "\n" + (item.Source ?? "") + "\n" + (item.Message ?? "") + "\n" + (item.Role ?? "") + "\n" + (item.Phase ?? "") + "\n" + (item.Moon ?? "") + "\n" + (item.Seed.HasValue ? item.Seed.Value.ToString(CultureInfo.InvariantCulture) : "") + "\n" + (item.ObjectKey ?? "") + "\n" + (item.EventType ?? "") + "\n" + stack;
        }

        static bool SameContext(DiagnosticEvent prior, DiagnosticEvent item)
        {
            return ContextKey(prior) == ContextKey(item);
        }

        internal void Add(DiagnosticEvent item)
        {
            item.Message = DiagnosticsText.Clean(item.Message);
            item.Source = DiagnosticsText.Clean(item.Source);
            bool stackCut;
            item.Stack = string.IsNullOrEmpty(item.Stack) ? null : DiagnosticsText.CleanLimited(item.Stack, 12288, out stackCut);
            if (string.IsNullOrEmpty(item.EventType))
            {
                string mesh = LogContract.MeshName(item.Message);
                if (mesh != null)
                {
                    item.EventType = "NavMesh.UnreadableMesh";
                    if (string.IsNullOrEmpty(item.Detail)) item.Detail = LogContract.NavMeshDetail(mesh);
                }
            }
            item.Detail = LogContract.Bound(item.Detail);
            item.Bytes = Encoding.UTF8.GetByteCount(item.Message ?? "") + Encoding.UTF8.GetByteCount(item.Stack ?? "") + Encoding.UTF8.GetByteCount(item.Detail ?? "") + Encoding.UTF8.GetByteCount(item.Source ?? "");
            if (item.Bytes > 24 * 1024)
            {
                item.Detail = "{\"capture\":\"partial\",\"truncatedFields\":[\"event\"]}";
                item.Bytes = Encoding.UTF8.GetByteCount(item.Message ?? "") + Encoding.UTF8.GetByteCount(item.Stack ?? "") + Encoding.UTF8.GetByteCount(item.Detail) + Encoding.UTF8.GetByteCount(item.Source ?? "");
            }
            if (item.SchemaVersion < 1) item.SchemaVersion = string.IsNullOrEmpty(item.EventType) ? 1 : 2;
            lock (gate)
            {
                if (string.IsNullOrEmpty(item.SessionId)) item.SessionId = SessionId;
                if (string.IsNullOrEmpty(item.Role)) item.Role = Role;
                if (string.IsNullOrEmpty(item.Phase)) item.Phase = Phase;
                if (string.IsNullOrEmpty(item.Moon)) item.Moon = Moon;
                if (!item.Seed.HasValue) item.Seed = Seed;
                if (item.Repeats < 1) item.Repeats = 1;
                string key = ContextKey(item);
                DiagnosticEvent prior;
                if (byContext.TryGetValue(key, out prior))
                {
                    prior.Repeats += item.Repeats;
                    return;
                }
                bool overCount = pending.Count >= 2000;
                bool overBytes = pendingBytes + item.Bytes > ByteBudget;
                if (overCount || overBytes)
                {
                    int dropAt = -1;
                    for (int i = 0; i < pending.Count; i++)
                    {
                        if (pending[i].Level == "State" || pending[i].Level == "Info") { dropAt = i; break; }
                    }
                    if (dropAt < 0 || (item.Level != "Error" && item.Level != "Fatal"))
                    {
                        dropped++;
                        return;
                    }
                    pendingBytes -= pending[dropAt].Bytes;
                    byContext.Remove(ContextKey(pending[dropAt]));
                    pending.RemoveAt(dropAt);
                    dropped++;
                    if (pendingBytes + item.Bytes > ByteBudget)
                    {
                        dropped++;
                        return;
                    }
                }
                sequence++;
                item.Sequence = sequence;
                if (string.IsNullOrEmpty(item.EventId)) item.EventId = "event-" + Guid.NewGuid().ToString("N");
                pending.Add(item);
                pendingBytes += item.Bytes;
                byContext[key] = item;
            }
        }

        internal string Flush()
        {
            DiagnosticEvent[] live;
            DiagnosticEvent[] batch;
            int lost;
            lock (gate)
            {
                if (pending.Count == 0) return null;
                string session = pending[0].SessionId;
                int take = 0;
                for (int i = 0; i < pending.Count && take < 150; i++) if (pending[i].SessionId == session) take++;
                live = new DiagnosticEvent[take];
                batch = new DiagnosticEvent[take];
                int filled = 0;
                for (int i = 0; i < pending.Count && filled < take; i++)
                {
                    if (pending[i].SessionId != session) continue;
                    live[filled] = pending[i];
                    batch[filled] = CopyEvent(pending[i]);
                    filled++;
                }
                lost = dropped;
            }
            string batchId = "batch-" + Guid.NewGuid().ToString("N");
            string json = Fit(batchId, ref batch, lost);
            try
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, batchId + ".json");
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, json, new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temporary, path);
                lock (gate)
                {
                    for (int i = 0; i < batch.Length; i++)
                    {
                        if (!pending.Contains(live[i])) continue;
                        if (live[i].Repeats <= batch[i].Repeats)
                        {
                            pendingBytes -= live[i].Bytes;
                            byContext.Remove(ContextKey(live[i]));
                            pending.Remove(live[i]);
                        }
                        else KeepRemainder(live[i], batch[i].Repeats);
                    }
                    dropped -= lost;
                    if (dropped < 0) dropped = 0;
                }
                Trim();
                return path;
            }
            catch (Exception)
            {
                return null;
            }
        }

        string Fit(string batchId, ref DiagnosticEvent[] batch, int lost)
        {
            string json = Build(batchId, batch, lost);
            while (batch.Length > 1 && new UTF8Encoding(false).GetByteCount(json) > 200000)
            {
                DiagnosticEvent[] smaller = new DiagnosticEvent[batch.Length / 2];
                Array.Copy(batch, smaller, smaller.Length);
                batch = smaller;
                json = Build(batchId, batch, lost);
            }
            return json;
        }

        internal string[] QueuedFiles()
        {
            return Files("batch-*.json");
        }

        internal string[] ReportFiles()
        {
            return Files("report-*.json");
        }

        string[] Files(string pattern)
        {
            if (!Directory.Exists(directory)) return new string[0];
            string[] files = Directory.GetFiles(directory, pattern);
            Array.Sort(files, delegate(string left, string right) { return File.GetLastWriteTimeUtc(left).CompareTo(File.GetLastWriteTimeUtc(right)); });
            return files;
        }

        internal int Pending
        {
            get { lock (gate) return pending.Count; }
        }

        string Build(string batchId, DiagnosticEvent[] batch, int lost)
        {
            string session = batch.Length > 0 && !string.IsNullOrEmpty(batch[0].SessionId) ? batch[0].SessionId : SessionId;
            StringBuilder json = new StringBuilder();
            json.Append("{\"batchId\":").Append(Quote(batchId))
                .Append(",\"sessionId\":").Append(Quote(session))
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
                    .Append(",\"repeats\":").Append(item.Repeats.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"level\":").Append(Quote(item.Level ?? ""))
                    .Append(",\"source\":").Append(Quote(item.Source ?? ""))
                    .Append(",\"message\":").Append(Quote(item.Message ?? ""))
                    .Append(",\"utc\":").Append(Quote(item.Utc ?? ""))
                    .Append(",\"role\":").Append(Quote(item.Role ?? Role ?? ""))
                    .Append(",\"phase\":").Append(Quote(item.Phase ?? ""))
                    .Append(",\"moon\":").Append(Quote(item.Moon ?? ""));
                if (item.Seed.HasValue) json.Append(",\"seed\":").Append(item.Seed.Value.ToString(CultureInfo.InvariantCulture));
                if (item.SchemaVersion > 1) json.Append(",\"schemaVersion\":").Append(item.SchemaVersion.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(item.EventType)) json.Append(",\"eventType\":").Append(Quote(item.EventType));
                if (!string.IsNullOrEmpty(item.Stack)) json.Append(",\"stack\":").Append(Quote(item.Stack));
                if (!string.IsNullOrEmpty(item.ObjectKey)) json.Append(",\"objectKey\":").Append(Quote(item.ObjectKey));
                if (!string.IsNullOrEmpty(item.Scene)) json.Append(",\"scene\":").Append(Quote(item.Scene));
                if (item.Frame > 0) json.Append(",\"frame\":").Append(item.Frame.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(item.ContextStatus)) json.Append(",\"contextStatus\":").Append(Quote(item.ContextStatus));
                if (!string.IsNullOrEmpty(item.Detail)) json.Append(",\"detail\":").Append(item.Detail);
                json.Append('}');
            }
            json.Append("]}");
            return json.ToString();
        }

        internal static void KeepRemainder(DiagnosticEvent live, int delivered)
        {
            if (live == null || live.Repeats <= delivered) return;
            live.Repeats -= delivered;
            live.EventId = "event-" + Guid.NewGuid().ToString("N");
        }

        internal static void TrimStored(string folder)
        {
            DiagnosticsOutbox spare = new DiagnosticsOutbox(folder, "trim", "trim");
            spare.Trim();
        }

        static DiagnosticEvent CopyEvent(DiagnosticEvent item)
        {
            return new DiagnosticEvent
            {
                EventId = item.EventId,
                SessionId = item.SessionId,
                Sequence = item.Sequence,
                Repeats = item.Repeats,
                Level = item.Level,
                Source = item.Source,
                Message = item.Message,
                Utc = item.Utc,
                Role = item.Role,
                Phase = item.Phase,
                Moon = item.Moon,
                Seed = item.Seed,
                EventType = item.EventType,
                Stack = item.Stack,
                ObjectKey = item.ObjectKey,
                Detail = item.Detail,
                SchemaVersion = item.SchemaVersion,
                Scene = item.Scene,
                Frame = item.Frame,
                ContextStatus = item.ContextStatus,
                Bytes = item.Bytes
            };
        }

        void Trim()
        {
            if (!Directory.Exists(directory)) return;
            FileInfo[] all = new DirectoryInfo(directory).GetFiles();
            var kept = new List<FileInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                string name = all[i].Name;
                if (name.StartsWith("batch-", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("report-", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".rejected", StringComparison.OrdinalIgnoreCase))
                    kept.Add(all[i]);
            }
            FileInfo[] files = kept.ToArray();
            long total = 0;
            Array.Sort(files, delegate(FileInfo left, FileInfo right) { return right.LastWriteTimeUtc.CompareTo(left.LastWriteTimeUtc); });
            DateTime cutoff = DateTime.UtcNow.AddDays(-3);
            for (int i = 0; i < files.Length; i++)
            {
                total += files[i].Length;
                if (total > 50L * 1024L * 1024L || files[i].LastWriteTimeUtc < cutoff) files[i].Delete();
            }
        }

        internal static int Upload(string endpoint, string token, string pathSuffix, string body, out string responseText)
        {
            responseText = "";
            return UploadRequest(endpoint, token, pathSuffix, body, out responseText);
        }

        static int UploadRequest(string endpoint, string token, string pathSuffix, string body, out string responseText)
        {
            responseText = "";
            if (!DiagnosticsText.CanUpload(endpoint) || string.IsNullOrWhiteSpace(token)) return 0;
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(endpoint.Trim().TrimEnd('/') + pathSuffix);
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Timeout = 10000;
            request.Headers[HttpRequestHeader.Authorization] = "Bearer " + token.Trim();
            byte[] raw = new UTF8Encoding(false).GetBytes(body);
            byte[] bytes = Gzip(raw);
            if (bytes != raw) request.Headers["Content-Encoding"] = "gzip";
            request.ContentLength = bytes.Length;
            try
            {
                using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                {
                    int status = (int)response.StatusCode;
                    using (StreamReader reader = new StreamReader(response.GetResponseStream())) responseText = reader.ReadToEnd();
                    return status;
                }
            }
            catch (WebException error)
            {
                HttpWebResponse response = error.Response as HttpWebResponse;
                if (response == null) return 0;
                return (int)response.StatusCode;
            }
        }

        static byte[] Gzip(byte[] raw)
        {
            try
            {
                using (MemoryStream memory = new MemoryStream())
                {
                    using (GZipStream gzip = new GZipStream(memory, CompressionMode.Compress, true)) gzip.Write(raw, 0, raw.Length);
                    return memory.ToArray();
                }
            }
            catch (Exception)
            {
                return raw;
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
