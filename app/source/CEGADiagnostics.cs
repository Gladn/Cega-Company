using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GameNetcodeStuff;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.diagnostics", "CEGA Diagnostics", "1.2.0")]
    public sealed class DiagnosticsPlugin : BaseUnityPlugin
    {
        DiagnosticsListener listener;
        DiagnosticsOutbox outbox;
        Thread worker;
        AutoResetEvent wake;
        volatile bool running;
        float nextSample;
        int waitMs = 30000;
        string endpoint;
        string bootstrap;
        string uploadToken;

        private void Awake()
        {
            ConfigEntry<bool> upload = Config.Bind("Diagnostics", "Upload", true, "Send errors and world state. Nothing is sent until Endpoint is set.");
            ConfigEntry<string> mode = Config.Bind("Diagnostics", "Mode", "ErrorsOnly", "Off, ErrorsOnly, or DiagnosticSession.");
            ConfigEntry<string> endpointEntry = Config.Bind("Diagnostics", "Endpoint", "", "HTTPS diagnostics address.");
            ConfigEntry<string> tokenEntry = Config.Bind("Diagnostics", "UploadToken", "", "Registration key. The computer token is stored locally.");
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return;
            if (!upload.Value || PreferenceDisables(local, upload))
            {
                WritePreference(local, false);
                return;
            }
            if (string.Equals(mode.Value, "Off", StringComparison.OrdinalIgnoreCase)) return;
            WritePreference(local, true);
            endpoint = endpointEntry.Value;
            bootstrap = tokenEntry.Value;
            outbox = new DiagnosticsOutbox(
                Path.Combine(local, "CEGA Company", "Diagnostics"),
                "menu-startup",
                LoadPeer(Path.Combine(local, "CEGA Company", "Diagnostics")));
            outbox.Role = "unknown";
            outbox.ProductVersion = "1.39";
            listener = new DiagnosticsListener(outbox, mode.Value);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            wake = new AutoResetEvent(false);
            running = true;
            worker = new Thread(Drain);
            worker.IsBackground = true;
            worker.Name = "CEGA Diagnostics";
            worker.Start();
        }

        bool PreferenceDisables(string local, ConfigEntry<bool> upload)
        {
            string pref = Path.Combine(local, "CEGA Company", "Preferences.json");
            if (!File.Exists(pref)) return false;
            string text = File.ReadAllText(pref);
            if (text.IndexOf("\"upload\":false", StringComparison.Ordinal) < 0) return false;
            if (!upload.Value) return true;
            DateTime prefTime = File.GetLastWriteTimeUtc(pref);
            DateTime cfgTime = File.Exists(Config.ConfigFilePath) ? File.GetLastWriteTimeUtc(Config.ConfigFilePath) : DateTime.MinValue;
            if (cfgTime > prefTime) return false;
            try { upload.Value = false; Config.Save(); }
            catch (Exception) { }
            return true;
        }

        static void WritePreference(string local, bool enabled)
        {
            try
            {
                string folder = Path.Combine(local, "CEGA Company");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "Preferences.json");
                string body = enabled ? "{\"upload\":true}" : "{\"upload\":false}";
                File.WriteAllText(path, body, new UTF8Encoding(false));
            }
            catch (Exception) { }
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
            try { RememberContext(); }
            catch (Exception) { }
            if (Time.unscaledTime < nextSample) return;
            nextSample = Time.unscaledTime + 20f;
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
                Message = Describe(round),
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
                string token = EnsureToken();
                while (outbox.Pending > 0)
                {
                    if (outbox.Flush() == null) break;
                }
                if (string.IsNullOrEmpty(token) || !DiagnosticsText.CanUpload(endpoint)) return false;
                string[] files = outbox.QueuedFiles();
                bool sent = false;
                for (int i = 0; i < files.Length; i++)
                {
                    string body = File.ReadAllText(files[i]);
                    string ignored;
                    int result = DiagnosticsOutbox.Upload(endpoint, token, "/api/v1/diagnostics/batches", body, out ignored);
                    if (result == 1)
                    {
                        File.Delete(files[i]);
                        sent = true;
                        continue;
                    }
                    if (result < 0) File.Delete(files[i]);
                    else return false;
                }
                return sent || files.Length == 0;
            }
            catch (Exception) { return false; }
        }

        string EnsureToken()
        {
            if (!string.IsNullOrEmpty(uploadToken)) return uploadToken;
            string path = Path.Combine(outbox.Folder, "install-token");
            if (File.Exists(path))
            {
                string saved = File.ReadAllText(path).Trim();
                if (saved.Length >= 32) { uploadToken = saved; return saved; }
            }
            string installId = "install-" + Guid.NewGuid().ToString("N");
            string response;
            int result = DiagnosticsOutbox.Upload(endpoint, bootstrap, "/api/v1/diagnostics/installs", "{\"installId\":\"" + installId + "\"}", out response);
            if (result != 1) return null;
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
                System.Reflection.PropertyInfo property = game.GetType().GetProperty("currentLobby");
                if (property == null) return "";
                object value = property.GetValue(game, null);
                if (value == null) return "";
                string text = value.ToString();
                StringBuilder digits = new StringBuilder();
                for (int i = 0; i < text.Length; i++) if (text[i] >= '0' && text[i] <= '9') digits.Append(text[i]);
                string id = digits.ToString();
                if (id.Length < 4 || id == "0") return "";
                return id;
            }
            catch (Exception) { return ""; }
        }

        private void OnDestroy()
        {
            running = false;
            if (wake != null) wake.Set();
            if (outbox != null) outbox.Flush();
            if (listener != null) BepInEx.Logging.Logger.Listeners.Remove(listener);
            if (worker != null && worker.IsAlive) worker.Join(4000);
        }

        static string Describe(StartOfRound round)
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
            text.Append(" crew=").Append(Crew(round));
            return text.ToString();
        }

        static string Crew(StartOfRound round)
        {
            if (round.allPlayerScripts == null) return "";
            StringBuilder crew = new StringBuilder();
            string selfAddress = LocalAddress();
            int count = 0;
            for (int i = 0; i < round.allPlayerScripts.Length && count < 32; i++)
            {
                PlayerControllerB player = round.allPlayerScripts[i];
                if (player == null || (!player.isPlayerControlled && player.playerSteamId == 0)) continue;
                if (crew.Length > 0) crew.Append(';');
                crew.Append(ShortName(player.playerUsername));
                crew.Append('#').Append(player.playerSteamId);
                if (player.isPlayerDead) crew.Append(":dead");
                if (GameNetworkManager.Instance != null && player == GameNetworkManager.Instance.localPlayerController && selfAddress.Length > 0)
                    crew.Append('@').Append(selfAddress);
                count++;
            }
            return crew.ToString();
        }

        static string ShortName(string value)
        {
            if (string.IsNullOrEmpty(value)) return "player";
            StringBuilder name = new StringBuilder();
            for (int i = 0; i < value.Length && name.Length < 24; i++)
            {
                char c = value[i];
                if (c == ';' || c == '#' || c == '@' || c == ' ') name.Append('_');
                else name.Append(c);
            }
            return name.ToString();
        }

        static string LocalAddress()
        {
            try
            {
                IPAddress[] addresses = Dns.GetHostAddresses(Dns.GetHostName());
                for (int i = 0; i < addresses.Length; i++)
                {
                    if (addresses[i].AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addresses[i]))
                        return addresses[i].ToString();
                }
            }
            catch (Exception) { }
            return "";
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
