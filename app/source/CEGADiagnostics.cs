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
    [BepInPlugin("cega.company.diagnostics", "CEGA Diagnostics", "1.1.0")]
    public sealed class DiagnosticsPlugin : BaseUnityPlugin
    {
        DiagnosticsListener listener;
        DiagnosticsOutbox outbox;
        Thread worker;
        volatile bool running;
        float nextSample;
        string endpoint;
        string token;

        private void Awake()
        {
            ConfigEntry<bool> upload = Config.Bind("Diagnostics", "Upload", true, "Send errors and world state. Nothing is sent until Endpoint is set.");
            ConfigEntry<string> mode = Config.Bind("Diagnostics", "Mode", "ErrorsOnly", "Off, ErrorsOnly, or DiagnosticSession.");
            ConfigEntry<string> endpointEntry = Config.Bind("Diagnostics", "Endpoint", "", "HTTPS diagnostics address.");
            ConfigEntry<string> tokenEntry = Config.Bind("Diagnostics", "UploadToken", "", "Write token.");
            if (!upload.Value || string.Equals(mode.Value, "Off", StringComparison.OrdinalIgnoreCase)) return;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return;
            endpoint = endpointEntry.Value;
            token = tokenEntry.Value;
            outbox = new DiagnosticsOutbox(
                Path.Combine(local, "CEGA Company", "Diagnostics"),
                "menu-startup",
                "peer-" + Guid.NewGuid().ToString("N"));
            outbox.Role = "unknown";
            outbox.ProductVersion = "1.38";
            listener = new DiagnosticsListener(outbox, mode.Value);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            running = true;
            worker = new Thread(Drain);
            worker.IsBackground = true;
            worker.Name = "CEGA Diagnostics";
            worker.Start();
        }

        private void Update()
        {
            if (!running || Time.unscaledTime < nextSample) return;
            nextSample = Time.unscaledTime + 20f;
            try { Sample(); }
            catch (Exception) { }
        }

        void Sample()
        {
            StartOfRound round = StartOfRound.Instance;
            int seed = round == null ? 0 : round.randomMapSeed;
            outbox.UseRound(seed);
            outbox.Role = Role();
            outbox.AddState(new DiagnosticEvent
            {
                Level = "State",
                Source = "World",
                Message = Describe(round),
                Utc = DateTime.UtcNow.ToString("o"),
                Phase = Phase(round),
                Moon = Moon(round),
                Seed = seed
            });
        }

        void Drain()
        {
            while (running)
            {
                Thread.Sleep(30000);
                TrySend();
            }
            TrySend();
        }

        void TrySend()
        {
            try
            {
                string path = outbox.Flush();
                if (path == null || !DiagnosticsText.CanUpload(endpoint)) return;
                string body = File.ReadAllText(path);
                if (DiagnosticsOutbox.Upload(endpoint, token, body)) File.Delete(path);
            }
            catch (Exception) { }
        }

        private void OnDestroy()
        {
            running = false;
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
                if (!DiagnosticsText.Keep(mode, (int)eventArgs.Level)) return;
                outbox.Add(new DiagnosticEvent
                {
                    Level = eventArgs.Level.ToString(),
                    Source = source,
                    Message = eventArgs.Data == null ? "" : eventArgs.Data.ToString(),
                    Utc = DateTime.UtcNow.ToString("o")
                });
            }
            catch (Exception) { }
        }

        public void Dispose() { }
    }
}
