using System;
using System.IO;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace CEGACompany
{
    [BepInPlugin("cega.company.diagnostics", "CEGA Diagnostics", "1.0.0")]
    public sealed class DiagnosticsPlugin : BaseUnityPlugin
    {
        DiagnosticsListener listener;
        Thread worker;
        volatile bool running;

        private void Awake()
        {
            ConfigEntry<bool> upload = Config.Bind("Diagnostics", "Upload", true, "Keep technical error reports. Nothing is sent until Endpoint is set.");
            ConfigEntry<string> mode = Config.Bind("Diagnostics", "Mode", "ErrorsOnly", "Off, ErrorsOnly, or DiagnosticSession.");
            ConfigEntry<string> endpoint = Config.Bind("Diagnostics", "Endpoint", "", "HTTPS diagnostics address. Leave empty to keep reports on this PC.");
            ConfigEntry<string> token = Config.Bind("Diagnostics", "UploadToken", "", "Write token. It is not stored in the public repository.");
            if (!upload.Value || string.Equals(mode.Value, "Off", StringComparison.OrdinalIgnoreCase)) return;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return;
            DiagnosticsOutbox outbox = new DiagnosticsOutbox(
                Path.Combine(local, "CEGA Company", "Diagnostics"),
                "session-" + Guid.NewGuid().ToString("N"),
                "peer-" + Guid.NewGuid().ToString("N"));
            outbox.Role = "unknown";
            outbox.ProductVersion = "1.37";
            listener = new DiagnosticsListener(outbox, mode.Value);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            running = true;
            worker = new Thread(() => Drain(outbox, endpoint.Value, token.Value));
            worker.IsBackground = true;
            worker.Name = "CEGA Diagnostics";
            worker.Start();
        }

        void Drain(DiagnosticsOutbox outbox, string endpoint, string token)
        {
            while (running)
            {
                Thread.Sleep(30000);
                TrySend(outbox, endpoint, token);
            }
            TrySend(outbox, endpoint, token);
        }

        static void TrySend(DiagnosticsOutbox outbox, string endpoint, string token)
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
