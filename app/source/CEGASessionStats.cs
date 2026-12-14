using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace CEGACompany
{
    [BepInPlugin("cega.company.sessionstats", "CEGA Session Stats", "1.0.0")]
    [BepInDependency("OreoM.StatsTracker", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class SessionStats : BaseUnityPlugin
    {
        private static ManualLogSource log;
        private static ConfigEntry<bool> enabledArchive;
        private static StartOfRound currentLobby;
        private static SessionStatsArchive archive;
        private Harmony harmony;

        private void Awake()
        {
            log = Logger;
            enabledArchive = Config.Bind("Archive", "Enabled", true, "Save end-of-day reports on the host.");
            try
            {
                Type publisher = AccessTools.TypeByName("StatsTracker.Util.HttpSSE");
                MethodInfo publish = publisher == null ? null : AccessTools.Method(publisher, "PublishStats", new[] { typeof(string) });
                if (publish == null) throw new MissingMethodException("LCStatsTracker", "PublishStats");
                harmony = new Harmony("cega.company.sessionstats");
                harmony.Patch(publish, postfix: new HarmonyMethod(typeof(SessionStats), "SaveReport"));
                harmony.Patch(AccessTools.Method(typeof(StartOfRound), "ResetShip", Type.EmptyTypes),
                    postfix: new HarmonyMethod(typeof(SessionStats), "ResetRun"));
            }
            catch (Exception error)
            {
                if (harmony != null) harmony.UnpatchSelf();
                Logger.LogError("CEGA stats archive could not initialize: " + error.Message);
            }
        }

        private static void ResetRun()
        {
            archive = null;
            currentLobby = null;
        }

        private static void SaveReport(string __0)
        {
            StartOfRound lobby = StartOfRound.Instance;
            if (!enabledArchive.Value || lobby == null || !lobby.IsHost || string.IsNullOrWhiteSpace(__0)) return;
            try
            {
                if (archive == null || currentLobby != lobby)
                {
                    string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (string.IsNullOrEmpty(local)) throw new IOException("Local application data directory is unavailable.");
                    archive = new SessionStatsArchive(Path.Combine(local, "CEGA Company", "Stats"), DateTime.UtcNow);
                    currentLobby = lobby;
                }
                archive.Save(__0);
            }
            catch (IOException error) { log.LogWarning("Could not save a CEGA stats report: " + error.Message); }
            catch (UnauthorizedAccessException error) { log.LogWarning("Could not save a CEGA stats report: " + error.Message); }
        }

        private void OnDestroy()
        {
            if (harmony != null) harmony.UnpatchSelf();
            ResetRun();
        }
    }

    internal sealed class SessionStatsArchive
    {
        private readonly string directory;
        private int reports;

        internal SessionStatsArchive(string root, DateTime utcNow)
        {
            string name = utcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N");
            directory = Path.Combine(root, name);
        }

        internal string Save(string json)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "day-" + (reports + 1).ToString("D3", CultureInfo.InvariantCulture) + ".json");
            string pending = path + ".tmp";
            try
            {
                File.WriteAllText(pending, json, new UTF8Encoding(false));
                File.Move(pending, path);
                reports++;
                return path;
            }
            finally
            {
                if (File.Exists(pending)) File.Delete(pending);
            }
        }
    }
}
