using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GameNetcodeStuff;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.diagnostics", "CEGA Diagnostics", "1.4.14")]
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
        string uploadToken;
        bool stopped;
        int lastBatchStatus = int.MinValue;
        readonly FrameTimeCollector frames = new FrameTimeCollector();
        static System.Diagnostics.Process currentProcess;
        static PropertyInfo lobbyProperty;
        static bool lobbyLooked;
        readonly RoundEvidence evidence = new RoundEvidence();
        internal static ContextShot Published;
        public static bool ReportsMood;
        ConfigEntry<string> diagnosticMode;
        ConfigEntry<bool> uploadEnabled;
        static readonly object UnityGate = new object();
        static string unityMessage;
        static string unityStack;
        bool unityHooked;

        private void Awake()
        {
            ConfigEntry<bool> upload = Config.Bind("Diagnostics", "Upload", true, "Allow diagnostics after password activation in the CEGA installer.");
            ConfigEntry<string> mode = Config.Bind("Diagnostics", "Mode", "ErrorsOnly", "Off, ErrorsOnly, or DiagnosticSession.");
            ConfigEntry<string> endpointEntry = Config.Bind("Diagnostics", "Endpoint", "", "HTTPS diagnostics address.");
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) return;
            string folder = DiagnosticPreference.UploadFolder(local);
            if (!PreferenceAllows(local, upload, mode) || (uploadToken = DiagnosticPreference.ReadToken(folder)) == null)
            {
                DiagnosticsOutbox.TrimStored(folder);
                return;
            }
            endpoint = endpointEntry.Value;
            outbox = new DiagnosticsOutbox(folder, "menu-startup", LoadPeer(Path.GetDirectoryName(folder)));
            outbox.Role = "unknown";
            outbox.ProductVersion = DiagnosticPreference.ReadInstalledVersion(Application.dataPath);
            listener = new DiagnosticsListener(outbox, mode.Value);
            diagnosticMode = mode;
            uploadEnabled = upload;
            DiagnosticConsent.Publish(true, upload.Value, mode.Value);
            ReportsMood = DiagnosticConsent.Active;
            BepInEx.Logging.Logger.Listeners.Add(listener);
            Application.logMessageReceivedThreaded += OnUnityLog;
            unityHooked = true;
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
                StoreOptOut(local);
            if (decision == DiagnosticPreference.Decision.MirrorOff)
            {
                try { upload.Value = false; mode.Value = "Off"; Config.Save(); }
                catch (Exception) { }
                return false;
            }
            return decision == DiagnosticPreference.Decision.Allow;
        }

        static void StoreOptOut(string local)
        {
            string temp = null;
            try
            {
                string folder = Path.Combine(local, "CEGA Company");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "Preferences.json");
                temp = path + ".tmp";
                File.WriteAllText(temp, "{\"upload\":false}", new UTF8Encoding(false));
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
            if (diagnosticMode != null)
            {
                bool uploadOn = uploadEnabled == null || uploadEnabled.Value;
                DiagnosticConsent.Publish(listener != null, uploadOn, diagnosticMode.Value);
                ReportsMood = DiagnosticConsent.Active;
            }
            if (!running) return;
            frames.Add(Time.unscaledDeltaTime);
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
            ContextShot shot = new ContextShot();
            shot.Role = Role();
            shot.Phase = Phase(round);
            shot.Moon = Moon(round);
            shot.Seed = seed;
            string sceneName = "";
            try { sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; }
            catch (Exception) { sceneName = ""; }
            shot.Scene = sceneName ?? "";
            shot.Frame = Time.frameCount;
            shot.MonotonicMs = (long)(Time.realtimeSinceStartup * 1000f);
            shot.Status = string.IsNullOrEmpty(shot.Scene) ? "unknown" : "partial";
            Published = shot;
            outbox.Role = shot.Role;
            outbox.Phase = shot.Phase;
            outbox.Moon = shot.Moon;
            outbox.Seed = shot.Seed;
        }

        static void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (string.IsNullOrEmpty(stackTrace)) return;
            lock (UnityGate)
            {
                unityMessage = condition ?? "";
                unityStack = stackTrace;
            }
        }

        internal static string MatchingUnityStack(string message)
        {
            if (string.IsNullOrEmpty(message)) return null;
            lock (UnityGate)
            {
                if (unityStack == null || unityMessage != message) return null;
                string matched = unityStack;
                unityStack = null;
                unityMessage = null;
                return matched;
            }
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
                if (stopped || !DiagnosticConsent.Active || !DiagnosticsText.CanUpload(endpoint)) return false;
                if (!SendFiles(outbox.QueuedFiles(), uploadToken, "/api/v1/diagnostics/batches")) return false;
                return SendFiles(outbox.ReportFiles(), uploadToken, "/api/v1/diagnostics/reports");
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
                if (status == 401 || status == 403)
                {
                    stopped = true;
                    File.Delete(Path.Combine(outbox.Folder, "install-token"));
                    return false;
                }
                if (status == 400 || status == 409 || status == 413 || status == 426)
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
            ReportsMood = false;
            DiagnosticConsent.Publish(false, false, "Off");
            running = false;
            if (wake != null) wake.Set();
            if (unityHooked) Application.logMessageReceivedThreaded -= OnUnityLog;
            unityHooked = false;
            if (listener != null) BepInEx.Logging.Logger.Listeners.Remove(listener);
            if (worker != null && worker.IsAlive) worker.Join(8000);
            if (outbox != null) outbox.WaitForSessionFile(500);
            if (currentProcess != null) currentProcess.Dispose();
            currentProcess = null;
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
            string uncanny = UncannyLine();
            if (uncanny.Length > 0) text.Append(' ').Append(uncanny);
            return text.ToString();
        }

        static MethodInfo uncannySummary;

        static string UncannyLine()
        {
            try
            {
                if (uncannySummary == null)
                {
                    Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < loaded.Length; i++)
                    {
                        Type found = loaded[i].GetType("CEGACompany.UncannyStats");
                        if (found == null) continue;
                        uncannySummary = found.GetMethod("Summary", BindingFlags.Public | BindingFlags.Static);
                        break;
                    }
                }
                if (uncannySummary == null) return "";
                object text = uncannySummary.Invoke(null, null);
                return text == null ? "" : text.ToString();
            }
            catch (Exception)
            {
                return "";
            }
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
            return PerformanceFormat.Text(frames.Take(), ReadMemory());
        }

        static MemoryReading ReadMemory()
        {
            MemoryReading reading = new MemoryReading();
            try
            {
                reading.ManagedBytes = GC.GetTotalMemory(false);
                reading.ManagedKnown = true;
            }
            catch (Exception) { }
            try
            {
                if (currentProcess == null) currentProcess = System.Diagnostics.Process.GetCurrentProcess();
                currentProcess.Refresh();
                long workingSet = currentProcess.WorkingSet64;
                if (workingSet > 0)
                {
                    reading.WorkingSetBytes = workingSet;
                    reading.WorkingSetKnown = true;
                }
            }
            catch (Exception) { }
            return reading;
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

    static class DiagnosticConsent
    {
        internal static volatile bool Active;
        internal static string Mode = "Off";

        internal static void Publish(bool reports, bool upload, string mode)
        {
            Mode = string.IsNullOrEmpty(mode) ? "Off" : mode;
            Active = reports && upload && Mode != "Off";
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
                Exception error = eventArgs.Data as Exception;
                string message = error == null ? (eventArgs.Data == null ? "" : eventArgs.Data.ToString()) : error.Message;
                string stack = error == null ? null : error.StackTrace;
                if (error != null && error.InnerException != null && !string.IsNullOrEmpty(error.InnerException.StackTrace))
                    stack = (stack ?? "") + "\ninner " + error.InnerException.GetType().Name + "\n" + error.InnerException.StackTrace;
                if (string.IsNullOrEmpty(stack)) stack = DiagnosticsPlugin.MatchingUnityStack(message);
                if (!DiagnosticConsent.Active) return;
                if (!DiagnosticsText.Want(DiagnosticConsent.Mode, (int)eventArgs.Level, message)) return;
                string outcomeType;
                string outcomeDetail;
                bool outcome = DiagnosticsText.Outcome(message, out outcomeType, out outcomeDetail);
                ContextShot shot = DiagnosticsPlugin.Published;
                DiagnosticEvent item = new DiagnosticEvent
                {
                    Level = eventArgs.Level.ToString(),
                    Source = source,
                    Message = message,
                    Stack = stack,
                    Utc = DateTime.UtcNow.ToString("o")
                };
                if (outcome)
                {
                    item.EventType = outcomeType;
                    item.Detail = outcomeDetail;
                }
                if (shot != null)
                {
                    item.Role = shot.Role;
                    item.Phase = shot.Phase;
                    item.Moon = shot.Moon;
                    item.Seed = shot.Seed;
                    item.Scene = shot.Scene;
                    item.Frame = shot.Frame;
                    item.ContextStatus = shot.Status;
                }
                outbox.Add(item);
            }
            catch (Exception) { }
        }

        public void Dispose() { }
    }
}
