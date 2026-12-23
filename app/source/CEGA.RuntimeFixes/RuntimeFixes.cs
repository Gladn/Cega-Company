using BepInEx;

namespace CEGACompany
{
    // Independent of gameplay mod dependencies: establish the overlay before their Awake calls where possible.
    [BepInPlugin("cega.company.earlystartup", "CEGA Early Startup", "1.0.0")]
    public sealed class EarlyStartup : BaseUnityPlugin
    {
        private void Awake()
        {
            try
            {
                var config = new BepInEx.Configuration.ConfigFile(
                    System.IO.Path.Combine(Paths.ConfigPath, RuntimeFixes.PluginId + ".cfg"), false);
                config.SaveOnConfigSet = false;
                if (!config.Bind("Startup", "AutoSelectOnline", true).Value) return;
                Logger.LogInfo("Startup.Splash: early bootstrap; frame=" + UnityEngine.Time.frameCount);
                try
                {
                    Logger.LogInfo("Startup.Timing: early_native_finished=" + UnityEngine.Rendering.SplashScreen.isFinished);
                }
                catch (System.Exception error)
                {
                    Logger.LogWarning("Startup.Timing: early native probe unavailable: " + error.GetType().Name);
                }
                StartupSplashController.Show(Logger);
            }
            catch (System.Exception error)
            {
                Logger.LogWarning("Startup.Splash: early bootstrap unavailable: " + error.Message);
            }
        }
    }

    [BepInPlugin(PluginId, "CEGA Runtime Fixes", "1.3.37")]
    [BepInDependency("cega.company.earlystartup", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("LCBetterSaves", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("rectorado.JKConfig", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("imabatby.lethallevelloader", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Emil.UsualScrap", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.malco.lethalcompany.moreshipupgrades", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("FlipMods.TooManyEmotes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("HQ_Team.LethalThingsReloaded.Internals", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("egeadam.MoreScreams", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nomnomab.rollinggiant", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Ovchinikov.SnatchinBracken.Main", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class RuntimeFixes : BaseUnityPlugin
    {
        internal const string PluginId = "cega.company.runtimefixes";
        private RuntimePatchSet patches;

        private void Awake()
        {
            FixLog.Initialize(Logger);
            patches = new RuntimePatchSet(Config, Logger);
            patches.Register("Startup", "AutoSelectOnline",
                "Automatically select Online mode when the launch menu is enabled.",
                harmony => AutoOnlineStartup.Install(harmony, Logger), AutoOnlineStartup.Shutdown);
            patches.Register("Ship", "SaveMenuLookup",
                "Find inactive save menu controls.", harmony => SaveMenuFix.Install(harmony, Logger));
            patches.Register("Inventory", "ItemMatching",
                "Initialize missing JKConfig item matching data.", harmony => ItemMatchingFix.Install(harmony, Logger));
            patches.Register("Networking", "PrefabRegistration",
                "Skip identical network prefabs and log zero or conflicting ids without changing them.", harmony => PrefabRegistrationFix.Install(harmony, Logger));
            patches.Register("Inventory", "FuelCylinder",
                "Keep UsualScrap fuel cylinder timer writes on the server.", FuelCylinderFix.Install);
            patches.Register("Enemies", "VentSpawnIndex",
                "Validate received enemy spawn indices.", EnemyVentFix.Install);
            patches.Register("Interiors", "FacilityConnections",
                "Increase eligible facility doorway connections on all players.", harmony => FacilityConnections.Install(harmony, Logger), configurable: false);
            patches.Register("Weather", "MeteorLifecycle",
                "Retire meteors whose scene objects were destroyed.", MeteorFix.Install);
            patches.Register("Ship", "ScannerReadiness",
                "Skip scans while the local player is unavailable.", ScanFix.Install);
            patches.Register("Ship", "ScannerCartCollider",
                "Add a trigger to payload cart scan nodes and identify scan collider results.",
                harmony => ScanColliderFix.Install(harmony, Logger));
            patches.Register("Ship", "SuitSync",
                "Defer suit sync while the player or suit data is unavailable.", harmony => SuitSyncFix.Install(harmony, this), SuitSyncFix.Shutdown);
            patches.Register("Inventory", "PickupParenting",
                "Avoid network parent updates from local-only pickup visuals.", PickupParentFix.Install);
            patches.Register("Ship", "SpectatorCamera",
                "Guard spectator camera switches and cleanup.", SpectatorCameraFix.Install);
            patches.Register("Ship", "PhysicsRegion",
                "Skip player-physics cleanup after the players are already destroyed.", PhysicsRegionFix.Install);
            patches.Register("Ship", "FinesRoster",
                "Hide empty crew slots on the end-of-round fines list and keep that list above the amount due.", FinesPanelFix.Install);
            patches.Register("Audio", "ExtractionAudio",
                "Correct LGU evacuation voice categories and guard clip indices.", ExtractionAudioFix.Install);
            patches.Register("Ship", "EmoteCamera",
                "Guard TooManyEmotes camera cleanup during disconnect.", EmoteCameraFix.Install);
            patches.Register("Traps", "EnemyTeleport",
                "Enable teleporting enemies to valid navmesh positions.", EnemyTrapFix.Install);
            patches.Register("Traps", "PlayerDestination",
                "Validate player destinations in teleporter traps on the server.", harmony => PlayerTrapFix.Install(harmony, Logger));
            patches.Register("Audio", "DeathVoice",
                "Guard MoreScreams audio transitions around death and disconnect.", DeathVoiceFix.Install);
            patches.Register("Networking", "RollingGiantDisconnect",
                "Guard RollingGiant network state after disconnect.", RollingGiantDisconnectFix.Install);
            patches.Register("Diagnostics", "OwnershipWarnings",
                "Log the caller of rejected network ownership operations.", harmony => OwnershipDiagnostics.Install(harmony), OwnershipDiagnostics.Shutdown);
            patches.Register("Diagnostics", "BrackenBinding",
                "Observe SnatchinBracken binding and movement without changing gameplay.",
                harmony => BrackenDiagnostics.Install(harmony, Logger), BrackenDiagnostics.Shutdown);
        }

        private void OnDestroy()
        {
            if (patches != null) patches.Dispose();
        }
    }
}
