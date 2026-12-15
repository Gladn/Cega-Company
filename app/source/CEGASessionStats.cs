using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.sessionstats", "CEGA Session Stats", "1.3.6")]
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

        private static void ReportWriteError(Exception error)
        {
            if (log != null) log.LogWarning("Could not save a CEGA stats report: " + error.Message);
        }

        private static void ResetRun()
        {
            try
            {
                if (archive != null) archive.Complete();
            }
            catch (Exception error) { ReportWriteError(error); }
            archive = null;
            currentLobby = null;
        }

        private static void SaveReport(string __0)
        {
            StartOfRound lobby = StartOfRound.Instance;
            if (!enabledArchive.Value || lobby == null || !lobby.IsHost || string.IsNullOrWhiteSpace(__0)) return;
            string report = new string(__0.ToCharArray());
            try
            {
                if (archive == null || currentLobby != lobby)
                {
                    if (archive != null) archive.Complete();
                    string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (string.IsNullOrEmpty(local)) throw new IOException("Local application data directory is unavailable.");
                    archive = new SessionStatsArchive(Path.Combine(local, "CEGA Company", "Stats"), DateTime.UtcNow,
                        DiagnosticPreference.ReadInstalledVersion(Application.dataPath));
                    archive.OnError = ReportWriteError;
                    currentLobby = lobby;
                }
                archive.Enqueue(report, DiagnosticSession.Current);
            }
            catch (IOException error) { ReportWriteError(error); }
            catch (UnauthorizedAccessException error) { ReportWriteError(error); }
        }

        private void OnDestroy()
        {
            if (harmony != null) harmony.UnpatchSelf();
            ResetRun();
        }
    }
}
