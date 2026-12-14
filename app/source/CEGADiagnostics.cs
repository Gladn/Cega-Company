using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GameNetcodeStuff;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.diagnostics", "CEGA Diagnostics", "1.4.4")]
    [BepInDependency("cega.company.runtimefixes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("LethalCompanyModding.ShipInventoryUpdated", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class DiagnosticsPlugin : BaseUnityPlugin
    {
        DiagnosticsListener listener;
        DiagnosticsOutbox outbox;
        Thread worker;
        AutoResetEvent wake;
        volatile bool running;
        float nextSample;
        float nextContext;
        int waitMs = 30000;
        string endpoint;
        string bootstrap;
        string uploadToken;
        bool stopped;
        int lastBatchStatus = int.MinValue;
        readonly List<float> frameTimes = new List<float>();
        float frameSeconds;
        static PropertyInfo lobbyProperty;
        static bool lobbyLooked;
        readonly RoundEvidence evidence = new RoundEvidence();

        private void Awake()
        {
            ConfigEntry<bool> upload = Config.Bind("Diagnostics", "Upload", true, "Send errors and world state. Nothing is sent until Endpoint is set.");
            ConfigEntry<string> mode = Config.Bind("Diagnostics", "Mode", "ErrorsOnly", "Off, ErrorsOnly, or DiagnosticSession.");
            ConfigEntry<string> endpointEntry = Config.Bind("Diagnostics", "Endpoint", "", "HTTPS diagnostics address.");
            ConfigEntry<string> tokenEntry = Config.Bind("Diagnostics", "UploadToken", "", "Registration key. The computer token is stored locally.");
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return;
            bool allowed = PreferenceAllows(local, upload, mode);
            if (!allowed)
            {
                DiagnosticsOutbox.TrimStored(Path.Combine(local, "CEGA Company", "Diagnostics"));
                return;
            }
            endpoint = endpointEntry.Value;
            bootstrap = tokenEntry.Value;
            outbox = new DiagnosticsOutbox(
                Path.Combine(local, "CEGA Company", "Diagnostics"),
                "menu-startup",
                LoadPeer(Path.Combine(local, "CEGA Company", "Diagnostics")));
            outbox.Role = "unknown";
            outbox.ProductVersion = ReadInstalledVersion();
            listener = new DiagnosticsListener(outbox, mode.Value);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            wake = new AutoResetEvent(false);
            running = true;
            worker = new Thread(Drain);
            worker.IsBackground = true;
            worker.Name = "CEGA Diagnostics";
            worker.Start();
        }

        bool PreferenceAllows(string local, ConfigEntry<bool> upload, ConfigEntry<string> mode)
        {
            string pref = Path.Combine(local, "CEGA Company", "Preferences.json");
            bool exists = File.Exists(pref);
            string text = null;
            if (exists)
            {
                try { text = File.ReadAllText(pref); }
                catch (Exception) { return false; }
            }
            DiagnosticPreference.Decision decision = DiagnosticPreference.Evaluate(upload.Value, mode.Value, exists, text);
            if (decision == DiagnosticPreference.Decision.WriteDisabled)
                WritePreference(local, false, true);
            if (decision == DiagnosticPreference.Decision.MirrorOff)
            {
                try { upload.Value = false; mode.Value = "Off"; Config.Save(); }
                catch (Exception) { }
                return false;
            }
            if (decision == DiagnosticPreference.Decision.WriteEnabled)
            {
                WritePreference(local, true, false);
                return true;
            }
            return decision == DiagnosticPreference.Decision.Allow;
        }

        static void WritePreference(string local, bool enabled, bool replace)
        {
            string temp = null;
            try
            {
                string folder = Path.Combine(local, "CEGA Company");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "Preferences.json");
                if (File.Exists(path) && !replace) return;
                string body = enabled ? "{\"upload\":true}" : "{\"upload\":false}";
                temp = path + ".tmp";
                File.WriteAllText(temp, body, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                temp = null;
            }
            catch (Exception)
            {
                if (temp != null)
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch (Exception) { }
                }
            }
        }

        static string LoadPeer(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "peer-id");
                if (File.Exists(path))
                {
                    string saved = File.ReadAllText(path).Trim();
                    if (saved.Length >= 8 && saved.Length <= 80) return saved;
                }
                string created = "peer-" + Guid.NewGuid().ToString("N");
                File.WriteAllText(path, created, new UTF8Encoding(false));
                return created;
            }
            catch (Exception)
            {
                return "peer-" + Guid.NewGuid().ToString("N");
            }
        }

        private void Update()
        {
            if (!running) return;
            float dt = Time.unscaledDeltaTime;
            if (dt < 0f) dt = 0f;
            frameTimes.Add(dt);
            frameSeconds += dt;
            while (frameTimes.Count > 1 && frameSeconds > 30f)
            {
                frameSeconds -= frameTimes[0];
                frameTimes.RemoveAt(0);
            }
            if (Time.unscaledTime < nextContext) return;
            nextContext = Time.unscaledTime + 1f;
            try
            {
                RememberContext();
                StartOfRound round = StartOfRound.Instance;
                evidence.Record(outbox, round, CountPlayers(round), Logger);
            }
            catch (Exception) { }
            if (Time.unscaledTime < nextSample) return;
            nextSample = Time.unscaledTime + 30f;
            try { Sample(); }
            catch (Exception) { }
        }

        void RememberContext()
        {
            StartOfRound round = StartOfRound.Instance;
            int seed = round == null ? 0 : round.randomMapSeed;
            string lobby = LobbyDigits();
            if (lobby.Length >= 4)
            {
                string shared = "lobby-" + lobby;
                if (shared.Length > 80) shared = shared.Substring(0, 80);
                outbox.UseSession(shared);
            }
            else outbox.UseRound(seed);
            outbox.Role = Role();
            outbox.Phase = Phase(round);
            outbox.Moon = Moon(round);
            outbox.Seed = seed;
        }

        void Sample()
        {
            StartOfRound round = StartOfRound.Instance;
            outbox.AddState(new DiagnosticEvent
            {
                Level = "State",
                Source = "World",
                Message = Describe(round, PerformanceText()),
                Utc = DateTime.UtcNow.ToString("o"),
                Phase = outbox.Phase,
                Moon = outbox.Moon,
                Seed = outbox.Seed
            });
        }

        void Drain()
        {
            while (running)
            {
                wake.WaitOne(waitMs);
                if (!running) break;
                waitMs = TrySend() ? 30000 : Math.Min(waitMs * 2, 300000);
            }
            TrySend();
        }

        bool TrySend()
        {
            try
            {
                while (outbox.Pending > 0)
                {
                    if (outbox.Flush() == null) break;
                }
                if (stopped || !DiagnosticsText.CanUpload(endpoint)) return false;
                string token = EnsureToken();
                if (string.IsNullOrEmpty(token)) return false;
                if (!SendFiles(outbox.QueuedFiles(), token, "/api/v1/diagnostics/batches")) return false;
                return SendFiles(outbox.ReportFiles(), token, "/api/v1/diagnostics/reports");
            }
            catch (Exception) { return false; }
        }

        bool SendFiles(string[] files, string token, string pathSuffix)
        {
            for (int i = 0; i < files.Length; i++)
            {
                string body = File.ReadAllText(files[i]);
                string ignored;
                int status = DiagnosticsOutbox.Upload(endpoint, token, pathSuffix, body, out ignored);
                if (pathSuffix.EndsWith("/batches", StringComparison.Ordinal) && status != lastBatchStatus)
                {
                    lastBatchStatus = status;
                    if (status >= 200 && status < 300) Logger.LogInfo("Diagnostics API accepted a batch.");
                    else Logger.LogWarning("Diagnostics API batch status: " + status);
                }
                if (status >= 200 && status < 300)
                {
                    File.Delete(files[i]);
                    continue;
                }
                if (status == 401)
                {
                    uploadToken = null;
                    string tokenPath = Path.Combine(outbox.Folder, "install-token");
                    if (File.Exists(tokenPath)) File.Delete(tokenPath);
                    return false;
                }
                if (status == 403)
                {
                    stopped = true;
                    File.WriteAllText(Path.Combine(outbox.Folder, "install-revoked"), "revoked", new UTF8Encoding(false));
                    return false;
                }
                if (status == 400 || status == 413)
                {
                    string rejected = files[i] + ".rejected";
                    if (File.Exists(rejected)) File.Delete(rejected);
                    File.Move(files[i], rejected);
                    continue;
                }
                return false;
            }
            return true;
        }

        string EnsureToken()
        {
            if (stopped || File.Exists(Path.Combine(outbox.Folder, "install-revoked"))) { stopped = true; return null; }
            if (!string.IsNullOrEmpty(uploadToken)) return uploadToken;
            string path = Path.Combine(outbox.Folder, "install-token");
            if (File.Exists(path))
            {
                string saved = File.ReadAllText(path).Trim();
                if (saved.Length >= 32) { uploadToken = saved; return saved; }
            }
            string installId = "install-" + Guid.NewGuid().ToString("N");
            string response;
            string body = "{\"installId\":\"" + installId + "\",\"peerId\":\"" + outbox.PeerId + "\"}";
            int status = DiagnosticsOutbox.Upload(endpoint, bootstrap, "/api/v1/diagnostics/installs", body, out response);
            if (status == 403) { stopped = true; return null; }
            if (status < 200 || status >= 300) return null;
            string marker = "\"uploadToken\":\"";
            int at = response == null ? -1 : response.IndexOf(marker, StringComparison.Ordinal);
            if (at < 0) return null;
            at += marker.Length;
            int end = response.IndexOf('"', at);
            if (end <= at) return null;
            string created = response.Substring(at, end - at);
            File.WriteAllText(path, created, new UTF8Encoding(false));
            uploadToken = created;
            return created;
        }

        static string LobbyDigits()
        {
            try
            {
                GameNetworkManager game = GameNetworkManager.Instance;
                if (game == null) return "";
                if (!lobbyLooked)
                {
                    lobbyLooked = true;
                    lobbyProperty = game.GetType().GetProperty("currentLobby");
                }
                if (lobbyProperty == null) return "";
                object value = lobbyProperty.GetValue(game, null);
                if (value == null) return "";
                FieldInfo valueField = value.GetType().GetField("Value");
                string text = valueField == null ? value.ToString() : Convert.ToString(valueField.GetValue(value));
                if (string.IsNullOrEmpty(text)) return "";
                StringBuilder digits = new StringBuilder();
                for (int i = 0; i < text.Length; i++) if (text[i] >= '0' && text[i] <= '9') digits.Append(text[i]);
                string id = digits.ToString();
                if (id.Length < 4 || id.Trim('0').Length == 0) return "";
                return id;
            }
            catch (Exception) { return ""; }
        }

        private void OnDestroy()
        {
            running = false;
            if (wake != null) wake.Set();
            if (listener != null) BepInEx.Logging.Logger.Listeners.Remove(listener);
            if (worker != null && worker.IsAlive) worker.Join(8000);
        }

        static string Describe(StartOfRound round, string performance)
        {
            if (round == null) return "phase=menu";
            StringBuilder text = new StringBuilder();
            text.Append("phase=").Append(Phase(round));
            text.Append(" moon=").Append(Moon(round));
            text.Append(" seed=").Append(round.randomMapSeed);
            TimeOfDay day = TimeOfDay.Instance;
            if (day != null)
            {
                text.Append(" quota=").Append(day.quotaFulfilled).Append('/').Append(day.profitQuota);
                text.Append(" deadline=").Append(day.daysUntilDeadline);
                text.Append(" hour=").Append(day.hour);
            }
            if (round.currentLevel != null) text.Append(" weather=").Append(round.currentLevel.currentWeather);
            text.Append(" living=").Append(round.livingPlayers);
            text.Append(" players=").Append(CountPlayers(round));
            text.Append(' ').Append(performance);
            return text.ToString();
        }

        static int CountPlayers(StartOfRound round)
        {
            if (round == null || round.allPlayerScripts == null) return 0;
            int count = 0;
            for (int i = 0; i < round.allPlayerScripts.Length; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (player != null && (player.isPlayerControlled || player.isPlayerDead)) count++;
            }
            return count;
        }

        string PerformanceText()
        {
            int samples = frameTimes.Count;
            float sum = 0;
            float[] copy = new float[samples];
            for (int i = 0; i < samples; i++) { copy[i] = frameTimes[i]; sum += copy[i]; }
            Array.Sort(copy);
            float average = samples == 0 ? 0 : sum / samples;
            float p95 = samples == 0 ? 0 : copy[(samples * 95) / 100];
            float p99 = samples == 0 ? 0 : copy[(samples * 99) / 100];
            int worst = samples == 0 ? 0 : Math.Max(1, samples / 100);
            float worstSum = 0;
            for (int i = samples - worst; i < samples; i++) worstSum += copy[i];
            float low = worst == 0 ? 0 : worstSum / worst;
            int fps = average <= 0.0001f ? 0 : (int)(1f / average);
            int lowFps = low <= 0.0001f ? 0 : (int)(1f / low);
            long ram = 0;
            try { ram = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64; }
            catch (Exception) { }
            frameTimes.Clear();
            frameSeconds = 0;
            return "fps=" + fps.ToString() + " low=" + lowFps.ToString()
                + " p95ms=" + ((int)(p95 * 1000f)).ToString()
                + " p99ms=" + ((int)(p99 * 1000f)).ToString()
                + " ram=" + (ram / (1024 * 1024)).ToString();
        }

        static string ReadInstalledVersion()
        {
            try
            {
                string data = Application.dataPath;
                if (string.IsNullOrEmpty(data)) return "unknown";
                DirectoryInfo parent = Directory.GetParent(data);
                if (parent == null) return "unknown";
                string receipt = Path.Combine(parent.FullName, "CegaCompany-install.json");
                if (!File.Exists(receipt)) return "unknown";
                Match match = Regex.Match(File.ReadAllText(receipt), "\"version\"\\s*:\\s*\"(\\d+\\.\\d+)\"");
                return match.Success ? match.Groups[1].Value : "unknown";
            }
            catch (Exception) { return "unknown"; }
        }

        static string Role()
        {
            GameNetworkManager game = GameNetworkManager.Instance;
            if (game == null) return "unknown";
            return game.isHostingGame ? "host" : "client";
        }

        static string Phase(StartOfRound round)
        {
            if (round == null) return "menu";
            if (round.inShipPhase) return "orbit";
            return round.shipHasLanded ? "landed" : "transit";
        }

        static string Moon(StartOfRound round)
        {
            if (round == null || round.currentLevel == null || string.IsNullOrEmpty(round.currentLevel.PlanetName)) return "";
            return round.currentLevel.PlanetName;
        }
    }

    sealed class DiagnosticsListener : ILogListener
    {
        readonly DiagnosticsOutbox outbox;
        readonly string mode;

        internal DiagnosticsListener(DiagnosticsOutbox outbox, string mode)
        {
            this.outbox = outbox;
            this.mode = mode;
        }

        public void LogEvent(object sender, LogEventArgs eventArgs)
        {
            try
            {
                if (eventArgs == null || eventArgs.Source == null) return;
                string source = eventArgs.Source.SourceName ?? "";
                if (source.IndexOf("CEGA Diagnostics", StringComparison.OrdinalIgnoreCase) >= 0) return;
                string message = eventArgs.Data == null ? "" : eventArgs.Data.ToString();
                if (!DiagnosticsText.Want(mode, (int)eventArgs.Level, message)) return;
                outbox.Add(new DiagnosticEvent
                {
                    Level = eventArgs.Level.ToString(),
                    Source = source,
                    Message = message,
                    Utc = DateTime.UtcNow.ToString("o")
                });
            }
            catch (Exception) { }
        }

        public void Dispose() { }
    }
}
