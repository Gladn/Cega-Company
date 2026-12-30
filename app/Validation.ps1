# Explicit compatibility policy for this Lethal Company pack.
# Enhanced_Monsters declares the Risk of Rain 2 loader alias. Resolve the
# loader requirement to the Mono Unity pack without importing RoR2 patchers.
function Resolve-CegaPackage([string]$Id) {
    if ($Id -notmatch '^([A-Za-z0-9_]+)-([A-Za-z0-9_]+)-(\d+\.\d+\.\d+)$') { throw "Invalid package: $Id" }
    $key = $Matches[1] + '-' + $Matches[2]
    $version = [version]$Matches[3]
    if ($key -eq 'Beaniebe-Beanie_Lib' -and $version -lt [version]'1.1.0') { $version = [version]'1.1.0' }
    if ($key -eq 'Magic_Wesley-Wesleys_Shenanigans' -and $version -lt [version]'1.0.26') { $version = [version]'1.0.26' }
    if ($key -eq 'pacoito-itolib' -and $version -lt [version]'0.9.3') { $version = [version]'0.9.3' }
    if ($key -eq 'Sparble-FacelessStalker') { throw "Original Faceless Stalker is blocked in Cega: $Id. Use AuroraBytes-FacelessStalker_Fork." }
    if ($key -in @('qwbarch-Mirage','qwbarch-MirageCore','qwbarch-MirageRevive','CptDristyler-MirageReviveV81','RugbugRedfern-Skinwalkers','LynxDev-OptimizedSkinwalkers','Coppertiel-MaskedEnemyOverhaulFork','ZetaArcade-SimpleMimicRevive')) {
        throw "Conflicting or alternative mimic stack blocked in Cega: $Id"
    }
    if ($key -in @('Steven-Custom_Boombox_Music','rafl-CustomBoomboxMusicFixed','CodeEnder-Custom_Boombox_Fix','KoderTeh-Boombox_Controller','FutureSavior-Boombox_Sync_Fix')) {
        throw "Obsolete boombox loader blocked in Cega: $Id"
    }
    if ($key -eq 'bbepis-BepInExPack') {
        $key = 'BepInEx-BepInExPack'
        $version = [version]'5.4.2305'
    }
    if ($key -eq 'BepInEx-BepInExPack' -and $version -lt [version]'5.4.2305') { $version = [version]'5.4.2305' }
    if ($key -eq 'mattymatty-MonkeyInjectionLibrary' -and $version -lt [version]'1.0.3') { $version = [version]'1.0.3' }
    if ($key -in @('RiskofThunder-BepInEx_GUI', 'RiskofThunder-FixPluginTypesSerialization', 'RiskofThunder-RoR2BepInExPack', 'pseudopulse-SeekersPatcher', 'score-MiscFixes')) {
        throw "Wrong-game dependency blocked: $Id. This package belongs to the RoR2 loader chain."
    }
    return "$key-$version"
}

function Assert-CegaBuild([string]$BepRoot, [string[]]$PackageIds) {
    foreach ($id in $PackageIds) {
        if ((Resolve-CegaPackage $id) -ne $id) { throw "Unresolved compatibility rule: $id" }
    }
    if (@($PackageIds | Where-Object { $_ -like '*-BepInExPack-*' }).Count -ne 1) { throw 'Expected exactly one BepInEx loader package.' }
    if ($PackageIds -notcontains 'mattymatty-MonkeyInjectionLibrary-1.0.3') { throw 'Required InjectionLibrary 1.0.3 is missing.' }
    $more = Join-Path $BepRoot 'plugins\notnotnotswipez-MoreCompany\MoreCompany.dll'
    if (!(Test-Path -LiteralPath $more -PathType Leaf)) { throw 'MoreCompany is missing from the built pack.' }
    $required = @{
        'mrgrm7-LethalCasino-1.1.3' = 'plugins\mrgrm7-LethalCasino\mrgrm7.LethalCasino.dll'
        'lethal_coder-Casino_v81_Patch-1.0.0' = 'plugins\lethal_coder-Casino_v81_Patch\casinov81patch\LethalCasinoPatch.dll'
        'TheBukaroTeam-NewRestartMod-1.0.2' = 'plugins\TheBukaroTeam-NewRestartMod\NewRestartMod.dll'
    }
    foreach ($id in $required.Keys) {
        if ($PackageIds -notcontains $id) { throw "Cega package missing: $id" }
        if (!(Test-Path -LiteralPath (Join-Path $BepRoot $required[$id]) -PathType Leaf)) { throw "Cega plugin missing: $id" }
    }
    $newFiles = @(
        'plugins\x753-More_Suits\MoreSuits.dll',
        'plugins\JuninCsr-Boombox_Controller_Remastered\BoomboxController.dll',
        'plugins\CEGABackgroundMusic\CEGABackgroundMusic.dll',
        'plugins\CEGARuntimeFixes\CEGARuntimeFixes.dll',
        'plugins\Y4NGZ313-Y4NGZContent\y4ngz-stranger-voice.bundle',
        'config\cega.company.backgroundmusic.cfg',
        'config\ALAN_TEAM.SkinwalkersCompat.cfg',
        'config\VirusTLNR.LethalIntelligence.cfg',
        'config\NightOfTheLivingMimic.cfg',
        'config\cega.company.mimicbalance.cfg',
        'plugins\CEGAMimicBalance\CEGAMimicBalance.dll',
        'plugins\CEGAUncanny\CEGAUncanny.dll',
        'plugins\CEGAShlyopok\CEGAShlyopok.dll',
        'plugins\CEGASoloAdmin\CEGASoloAdmin.dll',
        'plugins\CEGABaboonVoice\CEGABaboonVoice.dll',
        'plugins\MintyMods-HDLCPatch\HDLethalCompanyPatch.dll',
        'plugins\SleepyMiles-ResolutionAdjust\ResolutionAdjust.dll',
        'config\HDLCPatch.cfg',
        'config\Miles.ResolutionAdjust.cfg',
        'plugins\FlipMods-ObjectVolumeController\ObjectVolumeController.dll',
        'plugins\CEGACompany\CEGACompany.dll',
        'plugins\CEGACompany\cega-company.png',
        'config\TestAccount666.GoodItemScan.cfg',
        'config\cega.company.bodycamspectator.cfg',
        'plugins\CEGASpectatorBodyCam\CEGASpectatorBodyCam.dll'
    )
    # Standalone CEGA is the sole camera implementation.
    if (@(Get-ChildItem -LiteralPath (Join-Path $BepRoot 'plugins') -Filter 'OpenBodyCams.dll' -Recurse -File).Count) { throw 'Stock camera must not be packaged.' }
    $retired = @(Get-ChildItem -LiteralPath (Join-Path $BepRoot 'plugins') -Filter 'CEGABodyCam.dll' -Recurse -File -ErrorAction SilentlyContinue)
    if ($retired.Count -gt 0) { throw 'Retired CEGA Body Cam DLL must not be packaged.' }
    foreach ($relative in $newFiles) {
        if (!(Test-Path -LiteralPath (Join-Path $BepRoot $relative) -PathType Leaf)) { throw "Cega file missing: $relative" }
    }
    foreach ($id in @('ALAN_TEAM-SkinwalkersCompat-2.1.5','VirusTLNR-LethalIntelligenceExperimental-0.4.9','slayer6409-NightOfTheLivingMimic-1.2.1','VirusTLNR-MaskedInvisFix-0.0.3','Generic_GMD-Generic_Interiors-5.2.1','Magic_Wesley-WesleysInteriors-5.0.19','Beaniebe-Deepcore_Mines-1.0.9','KayNetsua-E_Gypt_Moon-2.0.27','DistinctBlaze-DistinctMoonVariety-3.0.5')) {
        if ($PackageIds -notcontains $id) { throw "Required Cega mimic package missing: $id" }
    }
    foreach ($packageKey in @('Generic_GMD-Generic_Interiors','Magic_Wesley-WesleysInteriors','Beaniebe-Deepcore_Mines','KayNetsua-E_Gypt_Moon','DistinctBlaze-DistinctMoonVariety')) {
        $content = Join-Path $BepRoot (Join-Path 'plugins' $packageKey)
        if (!(Test-Path -LiteralPath $content -PathType Container)) { throw "Cega content folder missing: $packageKey" }
        $assets = @(Get-ChildItem -LiteralPath $content -Recurse -File | Where-Object { $_.Extension -eq '.lethalbundle' -or $_.Extension -eq '.bundle' -or $_.Extension -eq '.assets' -or !$_.Extension })
        if (!$assets.Count) { throw "Cega content assets missing: $packageKey" }
    }
    if ($PackageIds -notcontains 'Zaggy1024-DunGenReferenceFixer-0.0.2') { throw 'DunGen reference compatibility patch is required for these interiors.' }
    if ($PackageIds -notcontains 'Magic_Wesley-Wesleys_Shenanigans-1.0.26') { throw 'Updated Wesley helper dependency is required.' }
    if ($PackageIds -notcontains 'pacoito-itolib-0.9.3') { throw 'v81-compatible itolib dependency is required.' }
    if (!(Get-ChildItem -LiteralPath (Join-Path $BepRoot 'patchers') -Recurse -File -Filter 'DunGenReferenceFixer.dll')) { throw 'DunGen reference preloader is missing.' }
    $creatures = @{
        'Reiko88-Observer-2.1.0' = 'Reiko888.Observers.dll'
        'SoftDiamond-RollingGiant-2.6.3' = 'RollingGiant.dll'
        'super_fucking_cool_and_badass_team-Biodiversity-0.2.95' = 'com.github.biodiversitylc.Biodiversity.dll'
        'x753-Peepers-1.0.5' = 'Peepers.dll'
        'Necessitas-LightBat-1.1.0' = 'LightBat.dll'
    }
    foreach ($id in $creatures.Keys) {
        if ($PackageIds -notcontains $id) { throw "New creature package missing: $id" }
        $key = $id.Substring(0,$id.LastIndexOf('-'))
        $folder = Join-Path (Join-Path $BepRoot 'plugins') $key
        if (!(Get-ChildItem -LiteralPath $folder -Recurse -File -Filter $creatures[$id])) { throw "New creature DLL missing: $id" }
    }
    foreach ($id in @('seechela-LethalElementsForky-1.4.2','Zigzag-LegendWeathers-2.2.2','rectorado-Kenjis_Weathers-1.1.2','mrov-WeatherRegistry-0.8.8')) {
        if ($PackageIds -notcontains $id) { throw "Missing weather package: $id" }
        $key = $id.Substring(0,$id.LastIndexOf('-'))
        $folder = Join-Path (Join-Path $BepRoot 'plugins') $key
        if (!(Test-Path -LiteralPath $folder -PathType Container)) { throw "Missing weather folder: $key" }
        if (!(Get-ChildItem -LiteralPath $folder -Recurse -File | Where-Object { $_.Extension -in @('.dll','.weatherbundle','.bundle') -or !$_.Extension })) { throw "Missing weather content: $key" }
    }
    $weather = Get-Content -LiteralPath (Join-Path $BepRoot 'config\mrov.WeatherRegistry.cfg') -Raw
    if (!$weather.Contains('First Day Clear Weather = true') -or !$weather.Contains('[Modded Weather: MajoraMoon]')) { throw 'Weather preset missing.' }
    if ($weather -notmatch '(?s)\[Modded Weather: Snowfall\].*?Default weight = 12') { throw 'Snowfall must keep its base weight of 12 in the shipped file.' }
    if ($weather -notmatch '(?s)\[Modded Weather: Blizzard\].*?Default weight = 5') { throw 'Blizzard must keep its base weight of 5 in the shipped file.' }
    foreach ($id in @('lukecripwalker-SnowDay-0.2.0','rkadery-ChristmasTreeDecor-1.0.1','ButteryStancakes-SnowyHolidayDropship-1.1.4')) {
        if ($PackageIds -notcontains $id) { throw "Missing Christmas package: $id" }
        $key = $id.Substring(0,$id.LastIndexOf('-'))
        $folder = Join-Path (Join-Path $BepRoot 'plugins') $key
        if (!(Get-ChildItem -LiteralPath $folder -Recurse -File -Filter '*.dll')) { throw "Missing Christmas plugin: $id" }
    }
    foreach ($id in $PackageIds) {
        if ($id -match 'Very_Lethal_Christmas|NewShip') { throw "Christmas package is outside this stage: $id" }
    }
    foreach ($relative in @(
        'plugins\CEGAChristmas\CEGAChristmas.dll',
        'config\cega.company.christmas.cfg',
        'config\daniel.lethalcompany.snowday.cfg',
        'config\butterystancakes.lethalcompany.snowyholidaydropship.cfg',
        'config\rkadery.ChristmasTreeDecor.cfg'
    )) {
        if (!(Test-Path -LiteralPath (Join-Path $BepRoot $relative) -PathType Leaf)) { throw "Cega Christmas file missing: $relative" }
    }
    $christmas = Get-Content -LiteralPath (Join-Path $BepRoot 'config\cega.company.christmas.cfg') -Raw
    foreach ($line in @('Mode = Auto','Decorations = true','DecorativeSnow = true','WeatherBoost = true','HolidayDropship = true','HolidayMonsters = false','HolidaySuits = false')) {
        if ($christmas -notmatch ('(?m)^'+[regex]::Escape($line)+'\s*$')) { throw "Christmas preset missing: $line" }
    }
    $snowDay = Get-Content -LiteralPath (Join-Path $BepRoot 'config\daniel.lethalcompany.snowday.cfg') -Raw
    foreach ($line in @('Christmas = Off','Amount = Patchy','Suppress flakes in = Snowfall,Blizzard')) {
        if ($snowDay -notmatch ('(?m)^'+[regex]::Escape($line)+'\s*$')) { throw "Snow Day preset missing: $line" }
    }
    $dropship = Get-Content -LiteralPath (Join-Path $BepRoot 'config\butterystancakes.lethalcompany.snowyholidaydropship.cfg') -Raw
    foreach ($line in @('SnowyChance = 0','NormalChance = 0','LegacyChance = 0')) {
        if ($dropship -notmatch ('(?m)^'+[regex]::Escape($line)+'\s*$')) { throw "Holiday dropship preset missing: $line" }
    }
    $tree = Get-Content -LiteralPath (Join-Path $BepRoot 'config\rkadery.ChristmasTreeDecor.cfg') -Raw
    foreach ($line in @('Christmas Tree Price = 10','RedPresent Box Price = 10','Blue Present Box Price = 10','Yellow Present Box Price = 10','Tall Red Present Box Price = 10')) {
        if ($tree -notmatch ('(?m)^'+[regex]::Escape($line)+'\s*$')) { throw "Christmas tree preset missing: $line" }
    }
    $insanity = Get-Content -LiteralPath (Join-Path $BepRoot 'config\com.insanitymod.lethalcompany.cfg') -Raw
    if ($insanity -notmatch '(?m)^ParanoiaSpawnWeight[ \t]*=[ \t]*5[ \t]*\r?$') { throw 'Paranoia weather weight must be 5.' }
    foreach ($entry in @('InsanityRateInFacility = 0.20', 'TeammateBuffRate = 0.04', 'LightBuffRate = 0.04', 'EnableMaskedTransform = false')) {
        if ($insanity -notmatch ('(?m)^' + [regex]::Escape($entry) + '\r?$')) { throw "Missing InsanityMod preset $entry" }
    }
    $inventory = Get-Content -LiteralPath (Join-Path $BepRoot 'config\org.lethalcompanymodding.shipinventoryupdated.cfg') -Raw
    if ($inventory -notmatch '(?m)^MaxItemCount[ \t]*=[ \t]*100[ \t]*\r?$') { throw 'Ship inventory capacity must be 100.' }
    if ($PackageIds -notcontains 'AuroraBytes-FacelessStalker_Fork-1.2.5') { throw 'Faceless Stalker Fork is missing.' }
    $stalkerPlugin = Join-Path $BepRoot 'plugins\AuroraBytes-FacelessStalker_Fork'
    foreach ($name in @('SlendermanMod.dll','slendermanbundle')) {
        if (!(Test-Path -LiteralPath (Join-Path $stalkerPlugin $name) -PathType Leaf)) { throw "Faceless Stalker file missing: $name" }
    }
    $stalker = Get-Content -LiteralPath (Join-Path $BepRoot 'config\sparble.slendermanmod.cfg') -Raw
    if ($stalker -notmatch '(?m)^Natural Spawn Chances = 0\s*$') { throw 'Faceless Stalker must not spawn naturally.' }
    if ($stalker -notmatch '(?m)^Page Spawning = All@1\s*$') { throw 'Faceless Stalker pages must stay at rarity 1.' }
    $abandoned = Get-Content -LiteralPath (Join-Path $BepRoot 'config\HQ_Team.abandonedcompanyassets.cfg') -Raw
    if ($abandoned -notmatch '(?m)^Abandoned Walkie-talkie \| Preset Moon Weights = lethal_company:all=\+5,') { throw 'Abandoned walkie spawn weight was not raised.' }
    if ($abandoned -notmatch '(?m)^Abandoned Flashlight \| Preset Moon Weights = lethal_company:all=\+8\s*$') { throw 'Abandoned flashlight spawn weight was not raised.' }
    if ($abandoned -match 'Abandoned TPZ|TZP') { throw 'Abandoned TZP spawn weights must stay at the mod default.' }
    foreach ($preset in @(
        @('mattymatty.MattyFixes.cfg','enabled = true','spawn_in_furniture = false'),
        @('uk.1a3.lethalfixes.cfg','Terminal Scan Command = false'),
        @('butterystancakes.lethalcompany.butteryfixes.cfg','ScanImprovements = true')
    )) {
        $settings = Get-Content -LiteralPath (Join-Path $BepRoot ('config\'+$preset[0]))
        foreach ($setting in $preset | Select-Object -Skip 1) {
            if ($settings -notcontains $setting) { throw "Patch compatibility preset missing: $($preset[0]) / $setting" }
        }
    }
    $legend = Get-Content -LiteralPath (Join-Path $BepRoot 'config\zigzag.legendweathers.cfg') -Raw
    if (!$legend.Contains('Enemy resurrection blacklist = Masked') -or !$legend.Contains('Remove Timer UI = false')) { throw 'Legend weather balance missing.' }
    $newPackages = @{
        'Terraformer9x-TerrasScrap-81.4.2' = 'TerrasScrap.dll'
        'Turkeysteaks-CoronerIntegrations-0.7.0' = 'Coroner - Integrations.dll'
        'Swaggies-BetterEXP-3.0.1' = 'LCBetterEXP.dll'
        'Swaggies-BetterPaycheck-0.9.2' = 'BetterPaycheck.dll'
        'DiggC-CruiserImproved-1.6.4' = 'DiggC.CruiserImproved.dll'
        'Pooble-LCBetterSaves-1.7.3' = 'LCBetterSaves.dll'
    }
    foreach ($id in $newPackages.Keys) {
        if ($PackageIds -notcontains $id) { throw "Missing Cega package: $id" }
        $key = $id.Substring(0,$id.LastIndexOf('-'))
        $folder = Join-Path (Join-Path $BepRoot 'plugins') $key
        if (!(Get-ChildItem -LiteralPath $folder -Recurse -File -Filter $newPackages[$id])) { throw "Missing Cega plugin: $key" }
    }
    if ($PackageIds -notcontains 'Beaniebe-Beanies_Furniture-1.0.6') { throw 'Furniture package missing.' }
    $furniture = Join-Path $BepRoot 'plugins\Beaniebe-Beanies_Furniture'
    if (!(Get-ChildItem -LiteralPath $furniture -Recurse -File -Filter '*.lethalbundle')) { throw 'Furniture content missing.' }
    $optimizationPlugins = @{
        'Zaggy1024-PathfindingLagFix-2.4.2' = 'PathfindingLagFix.dll'
        'Scoops-LethalSponge-1.4.3' = 'LethalSponge.dll'
        'chuxiaaaa-LoadingInfo-1.1.4' = 'LoadingInfo.dll'
        'DaanSmoki-ReviveDesyncPatch-1.0.0' = 'ReviveDesyncPatch.dll'
    }
    if ($PackageIds -notcontains 'RTLC-XUnity_AutoTranslator-5.6.11') { throw 'Offline translation engine is missing.' }
    $translationConfig=Get-Content -LiteralPath (Join-Path $BepRoot 'config\AutoTranslatorConfig.ini') -Raw
    foreach ($setting in @('Endpoint=','FallbackEndpoint=','Language=ru','FromLanguage=en','TextGetterCompatibilityMode=True','UseStaticTranslations=False','EnableTextureTranslation=False')) {
        if ($translationConfig -notmatch ('(?m)^'+[regex]::Escape($setting)+'\s*$')) { throw "Translation preset missing: $setting" }
    }
    foreach ($relative in @('config\Translation\ru\Text\CegaCompany.txt','plugins\CEGARussianFont\CEGARussianFont.dll','core\XUnity.Common.dll')) {
        if (!(Test-Path -LiteralPath (Join-Path $BepRoot $relative) -PathType Leaf)) { throw "Localization file missing: $relative" }
    }
    $online=Join-Path $BepRoot 'plugins\RTLC-XUnity_AutoTranslator\XUnity.AutoTranslator\Translators'
    if (@(Get-ChildItem -LiteralPath $online -Recurse -File -ErrorAction Stop).Count) { throw 'Online translation modules must be excluded.' }
    $profile = @{
        'mborsh.WiderShipMod.cfg' = @('Extended Side = Both','Enable New Navmesh = true')
        'TestAccount666.ShipWindows.cfg' = @('VanillaMode = false','5. Move Posters = false')
        'CelestialTint.cfg' = @('VanillaMode = false','ShipDoorAccess = false')
        'MelanieMelicious.furniturePack0.cfg' = @('Enable Fire Exit = false','Tree Items Chance = 0','XMAS Tree Ornament Influence = 0')
        'cega.company.bodycamspectator.cfg' = @('Resolution = 320','Framerate = 20','RenderDistance = 25')
        'TestAccount666.GoodItemScan.cfg' = @('Scan Node Delay = 0','Use Cache = true','Always Rescan = false','Scan Nodes Hard Limit = 60','Update Scan Node Text = false','Total Add Wait Multiplier = 20','Scan Node Update Timer = 0.6','SCRAP Appear Animation Speed = 1.0','SCRAP Disappear Animation Speed = 1.0')
        'FlipMods.BetterStamina.cfg' = @('CarryWeightPenaltyMultiplier = 0.65','IdleStaminaRegenMultiplier = 1.25','WalkStaminaRegenMultiplier = 1.1','SprintStaminaConsumptionMultiplier = 0.85','JumpStaminaConsumptionMultiplier = 0.85')
    }
    foreach ($file in $profile.Keys) {
        $config=Get-Content -LiteralPath (Join-Path $BepRoot ('config\'+$file)) -Raw
        foreach ($setting in $profile[$file]) {
            if ($config -notmatch ('(?m)^'+[regex]::Escape($setting)+'\s*$')) { throw "Performance/balance preset missing: $file / $setting" }
        }
    }
    $shipPlugins = [ordered]@{
        'mborsh-Wider_Ship_Mod-1.4.3' = 'WiderShipMod.dll'
        'sfDesat-Celestial_Tint-1.5.3' = 'CelestialTint.dll'
        'MelanieMelicious-MelanieMelicious_Utility_Furniture_Pack-2.0.6' = 'MelanieMeliciousUtilFurniture.dll'
    }
    foreach ($id in $shipPlugins.Keys) {
        if ($PackageIds -notcontains $id) { throw "Missing Expanded Ship package: $id" }
        $packageFolder = Join-Path $BepRoot ('plugins\' + $id.Substring(0, $id.LastIndexOf('-')))
        if (!(Get-ChildItem -LiteralPath $packageFolder -Recurse -File -Filter $shipPlugins[$id])) {
            throw "Missing Expanded Ship plugin: $($shipPlugins[$id])"
        }
    }
    foreach ($id in $optimizationPlugins.Keys) {
        if ($PackageIds -notcontains $id) { throw "Missing Cega optimization: $id" }
        $key = $id.Substring(0,$id.LastIndexOf('-'))
        if (!(Get-ChildItem -LiteralPath (Join-Path $BepRoot "plugins\$key") -Recurse -File -Filter $optimizationPlugins[$id])) { throw "Missing optimization DLL: $key" }
    }
    foreach ($id in @('mattymatty-AsyncLoggers-2.2.4','DiFFoZ-BepInEx_Faster_Load_AssetBundles_Patcher-1.2.0')) {
        if ($PackageIds -notcontains $id) { throw "Missing Cega patcher: $id" }
    }
    foreach ($dll in @('AsyncLoggers.dll','BepInExFasterLoadAssetBundles.dll')) {
        if (@(Get-ChildItem -LiteralPath (Join-Path $BepRoot 'patchers') -Recurse -File -Filter $dll).Count -ne 1) { throw "Expected exactly one preloader patcher: $dll" }
        if (Get-ChildItem -LiteralPath (Join-Path $BepRoot 'plugins') -Recurse -File -Filter $dll) { throw "Preloader misplaced inside plugins: $dll" }
    }
    $sponge = Get-Content -LiteralPath (Join-Path $BepRoot 'config\LethalSponge.cfg') -Raw
    foreach ($setting in @('fixFoliageLOD = false','fixCameraSettings = false','patchCameraScript = false','qualityOverrides = false','resizeTextures = false','fixComplexMeshes = false','verboseLogging = false')) {
        if (!$sponge.Contains($setting)) { throw "Missing Sponge compatibility setting: $setting" }
    }
    foreach ($id in @('AllToasters-SpectateEnemies-2.9.1','DeathWrench-FPSSpectate-1.0.4')) {
        if ($PackageIds -notcontains $id) { throw "Missing Cega spectating package: $id" }
    }
    foreach ($relative in @('plugins\AllToasters-SpectateEnemies\SpectateEnemy.dll','plugins\DeathWrench-FPSSpectate\FPSSpectate.dll','config\5Bit.FPSSpectate.cfg','config\SpectateEnemy.cfg')) {
        if (!(Test-Path -LiteralPath (Join-Path $BepRoot $relative) -PathType Leaf)) { throw "Missing Cega spectating file: $relative" }
    }
    $fps = Get-Content -LiteralPath (Join-Path $BepRoot 'config\5Bit.FPSSpectate.cfg') -Raw
    if (!$fps.Contains('Default to first person = true') -or !$fps.Contains('Keybind = V')) { throw 'First-person spectator preset missing.' }
    $fixPackages = @{
        'ButteryStancakes-MaskFixes-1.6.3' = 'MaskFixes.dll'
        'Hardy-LCMaxSoundsFix-1.2.0' = 'LCMaxSoundsFix.dll'
        'ButteryStancakes-EnemySoundFixes-1.9.23' = 'EnemySoundFixes.dll'
        'fumiko-CullFactory-2.1.0' = 'CullFactory.dll'
        'mattymatty-AdditionalNetworking-2.4.1' = 'AdditionalNetworking.dll'
        'Zaggy1024-SmartEnemyPathfinding-0.0.4' = 'SmartEnemyPathfinding.dll'
    }
    foreach ($id in $fixPackages.Keys) {
        if ($PackageIds -notcontains $id) { throw "Cega fix missing: $id" }
        $key = $id.Substring(0,$id.LastIndexOf('-'))
        $folder = Join-Path $BepRoot "plugins\$key"
        if (!(Get-ChildItem -LiteralPath $folder -Recurse -File -Filter $fixPackages[$id])) { throw "Cega fix DLL missing: $key" }
    }
    foreach ($pair in @(
        @('butterystancakes.lethalcompany.maskfixes.cfg','Patch Roaming Behavior = false'),
        @('butterystancakes.lethalcompany.maskfixes.cfg','Patch Hiding Behavior = false'),
        @('mattymatty.AdditionalNetworking.cfg','Boombox = false'),
        @('Zaggy1024.SmartEnemyPathfinding.cfg','GlobalRoaming = false'),
        @('com.fumiko.CullFactory.cfg','Culling type = DepthCulling')
    )) {
        $content = Get-Content -LiteralPath (Join-Path $BepRoot ('config\'+$pair[0])) -Raw
        if (!$content.Contains($pair[1])) { throw "Cega compatibility preset missing: $($pair[0]) / $($pair[1])" }
    }
    if (!('Mono.Cecil.AssemblyDefinition' -as [type])) { [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $BepRoot 'core\Mono.Cecil.dll'))) | Out-Null }
    $casino = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $BepRoot 'plugins\mrgrm7-LethalCasino\mrgrm7.LethalCasino.dll'))
    try {
        foreach ($member in $casino.MainModule.GetMemberReferences()) {
            if ($member.FullName -match 'MenuManager::DisplayMenuNotification|HUDManager::loadingDarkenScreen') { throw "Unrepaired Casino v81 API: $member" }
        }
    } finally { $casino.Dispose() }
    foreach ($id in @('HQ_Team-abandonedcompanyassetsfork-0.17.2','HQ_Team-LethalThingsReloaded-0.11.9','HQ_Team-FearOverhauledFORK-1.1.3','mr_hat-HatLib-0.0.8')) {
        if ($PackageIds -notcontains $id) { throw "Cega 1.02 content missing: $id" }
    }
    foreach ($pair in @(@('HQ_Team-abandonedcompanyassetsfork','AbandonedCompanyAssets.dll'),@('HQ_Team-LethalThingsReloaded','LethalThings.dll'),@('HQ_Team-FearOverhauledFORK','FearOverhauled.dll'),@('mr_hat-HatLib','HatLib.dll'))) {
        if (!(Get-ChildItem -LiteralPath (Join-Path $BepRoot ('plugins\'+$pair[0])) -Recurse -File -Filter $pair[1])) { throw "Cega 1.02 DLL missing: $($pair[1])" }
    }
    foreach ($pair in @(@('mr_hat-BasedItemSaving','BasedItemSaving.dll'),@('explodingMods-LethalMoonUnlocks','LethalMoonUnlocks.dll'),
            @('darmuh-LethalConstellations','LethalConstellations.dll'),@('darmuh-OpenLib','OpenLib.dll'),
            @('MikuOreo-LCStatsTracker','OreoM.StatsTracker.dll'),@('CEGASessionStats','CEGASessionStats.dll'),@('CEGADiagnostics','CEGADiagnostics.dll'))) {
        if (!(Get-ChildItem -LiteralPath (Join-Path $BepRoot ('plugins\'+$pair[0])) -Recurse -File -Filter $pair[1])) { throw "Missing progression or stats plugin: $($pair[1])" }
    }
    foreach ($pair in @(@('HQ_Team-abandonedcompanyassetsfork','acaregistry.duskmod'),@('HQ_Team-LethalThingsReloaded','lethalthingsregistry.duskmod'))) {
        $folder=Join-Path $BepRoot ('plugins\'+$pair[0])
        if (!(Get-ChildItem -LiteralPath $folder -Recurse -File -Filter $pair[1])) { throw "Dawn registry content missing: $($pair[1])" }
        if (!(Get-ChildItem -LiteralPath $folder -Recurse -File | Where-Object Name -like '*assets')) { throw "Content asset bundles missing: $($pair[0])" }
    }
    $fear=Get-Content -LiteralPath (Join-Path $BepRoot 'config\thej01.lc.FearOverhauled.cfg') -Raw
    foreach ($setting in @('Speed changes = true','Stamina changes = true','Climb speed changes = true','Adrenaline = true','No stamina loss from jumping = true')) {
        if (!$fear.Contains($setting)) { throw "Fear compatibility setting missing: $setting" }
    }
    foreach ($id in @('9_7_8-CompanyRnD-0.5.3','Y4NGZ313-Contracted-1.0.8','Y4NGZ313-Y4NGZCore-1.0.19','Y4NGZ313-Y4NGZInteractions-1.1.1')) {
        if ($PackageIds -notcontains $id) { throw "Research/contracts package missing: $id" }
    }
    foreach ($pair in @(@('9_7_8-CompanyRnD','CompanyRnD.dll'),@('Y4NGZ313-Contracted','Y4NGZCompany.dll'),@('Y4NGZ313-Y4NGZCore','Y4NGZCore.dll'),@('Y4NGZ313-Y4NGZInteractions','Y4NGZInteractions.dll'))) {
        if (!(Get-ChildItem -LiteralPath (Join-Path $BepRoot ('plugins\'+$pair[0])) -Recurse -File -Filter $pair[1])) { throw "Research/contracts DLL missing: $($pair[1])" }
    }
    $rnd=Join-Path $BepRoot 'plugins\9_7_8-CompanyRnD'
    $rndConfig=Get-Content -LiteralPath (Join-Path $BepRoot 'config\nine78.companyrnd.cfg') -Raw
    foreach ($setting in @('PriceMultiplier = 1.25','CostCurveBase = 2','GlobalPriceMultiplier = n')) {
        if (!$rndConfig.Contains($setting)) { throw "CompanyRnD economy setting missing: $setting" }
    }
    foreach ($gear in @('Featherfall','Plating','Hushed Steps','Low Profile','Headlamp','Wayfinder','Fog Vision')) {
        if ($rndConfig -notmatch ('(?m)^\[Gear - '+[regex]::Escape($gear)+'\]\s*\r?\nScope = Individual\s*$')) { throw "CompanyRnD individual scope missing: $gear" }
    }
    $fearCompatibility=Join-Path $BepRoot 'plugins\CEGAFearCompatibility\CEGAFearCompatibility.dll'
    if (!(Test-Path -LiteralPath $fearCompatibility -PathType Leaf)) { throw 'Fear player guard is missing.' }
    $fearAssemblyPath=Get-ChildItem -LiteralPath (Join-Path $BepRoot 'plugins\HQ_Team-FearOverhauledFORK') -Recurse -Filter FearOverhauled.dll
    $fearAssembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($fearAssemblyPath.FullName)
    try {
        $target=@($fearAssembly.MainModule.GetType('FearOverhauled.Patches.PlayerControllerBPatch').Methods | Where-Object Name -eq PostUpdate)
        if ($target.Count -ne 1 -or !$target[0].IsStatic -or $target[0].Parameters.Count -ne 1 -or $target[0].Parameters[0].ParameterType.FullName -ne 'GameNetcodeStuff.PlayerControllerB') { throw 'Unsupported Fear player guard target.' }
    } finally { $fearAssembly.Dispose() }
    if (!(Get-ChildItem -LiteralPath $rnd -Recurse -File -Filter 'companyrnd')) { throw 'CompanyRnD asset bundle missing.' }
    $contracts=Join-Path $BepRoot 'plugins\Y4NGZ313-Contracted'
    foreach ($asset in @('lgucontracts.bundle','bundy.bundle','bundy_paired_actions.json')) {
        if (!(Get-ChildItem -LiteralPath $contracts -Recurse -File -Filter $asset)) { throw "Contracted asset missing: $asset" }
    }
    $contractConfig=Get-Content -LiteralPath (Join-Path $BepRoot 'config\com.y4ngz.company.cfg') -Raw
    foreach ($setting in @('Reward Effects By Risk = D=credits:60;C=credits:60;B=credits:80;A=credits:100;S=credits:120','Penalty Effects By Risk = none','Suppress LGU Contract Shop = true')) {
        if (!$contractConfig.Contains($setting)) { throw "Contracted preset missing: $setting" }
    }
    foreach ($section in @('Blackout Audit','Quota')) {
        $disabledSetting = '(?m)^\[' + [regex]::Escape($section) + '\][ \t]*\r?\n(?:(?![ \t]*\[)[^\r\n]*\r?\n)*?^[ \t]*Enabled[ \t]*=[ \t]*false[ \t]*\r?$'
        if ($contractConfig -notmatch $disabledSetting) { throw "Contracted preset must disable [$section]." }
    }
    foreach ($id in @('FlipMods-TooManyEmotes-2.3.17','baggers-Ship_Comms-1.1.8','coderCleric-Poltergeist-1.2.12','SCREAMFORME-Poltergeist_Possession-1.0.0')) {
        if ($PackageIds -notcontains $id) { throw "Emotes/ghost/comms package missing: $id" }
    }
    foreach ($pair in @(@('FlipMods-TooManyEmotes','TooManyEmotes.dll'),@('baggers-Ship_Comms','ShipComms.dll'),@('coderCleric-Poltergeist','Poltergeist.dll'),@('SCREAMFORME-Poltergeist_Possession','PoltergeistPossession.dll'),@('CEGAGhostCompatibility','CEGAGhostCompatibility.dll'))) {
        if (!(Get-ChildItem -LiteralPath (Join-Path $BepRoot ('plugins\'+$pair[0])) -Recurse -File -Filter $pair[1])) { throw "Emotes/ghost/comms DLL missing: $($pair[1])" }
    }
    $ghost=Get-Content -LiteralPath (Join-Path $BepRoot 'config\coderCleric.Poltergeist.cfg') -Raw
    if (!$ghost.Contains('DefaultToVanilla = true')) { throw 'Default first-person spectator mode must be preserved.' }
    $possession=Get-Content -LiteralPath (Join-Path $BepRoot 'config\poltergeist.addon.possession.cfg') -Raw
    if (!$possession.Contains(',MaskedPlayerEnemy') -or !$possession.Contains('DrainPerSecond = 1')) { throw 'Possession/Masked AI compatibility setting missing.' }
    $emotes=Get-Content -LiteralPath (Join-Path $BepRoot 'config\FlipMods.TooManyEmotes.cfg') -Raw
    if (!$emotes.Contains('DisableBoomboxRequirement = true') -or !$emotes.Contains('EnableMaskedEnemiesEmoting = true') -or !$emotes.Contains('EmoteChanceOnEncounter = 0.08') -or !$emotes.Contains('AlwaysEmoteOnFirstEncounter = false') -or !$emotes.Contains('OverrideStopAndStareDuration = true')) { throw 'Emote audio/Masked compatibility preset missing.' }
    foreach ($pair in @(@('FlipMods-TooManyEmotes','emotes_0'),@('FlipMods-TooManyEmotes','radial_menu'),@('FlipMods-TooManyEmotes','compressed_audio'),@('coderCleric-Poltergeist','poltergeist'))) {
        if (!(Get-ChildItem -LiteralPath (Join-Path $BepRoot ('plugins\'+$pair[0])) -Recurse -File -Filter $pair[1])) { throw "Emote/ghost assets missing: $($pair[1])" }
    }
    $poltergeistPath=(Get-ChildItem -LiteralPath (Join-Path $BepRoot 'plugins\coderCleric-Poltergeist') -Recurse -File -Filter 'Poltergeist.dll').FullName
    $poltergeist=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($poltergeistPath)
    try {
        foreach ($field in @('vanillaMode','camControllerActive')) {
            if (!@($poltergeist.MainModule.GetType('Poltergeist.Patches').Fields | Where-Object { $_.Name -eq $field -and $_.IsStatic -and $_.FieldType.FullName -eq 'System.Boolean' }).Count) { throw "Ghost compatibility field missing: $field" }
        }
    } finally { $poltergeist.Dispose() }
    foreach ($target in @(@('AllToasters-SpectateEnemies','SpectateEnemy.dll','SpectateEnemy.SpectateEnemies',@('LateUpdate','ToggleSpectatingMode','SpectateNextEnemy','OnMenuKeyPressed','OnFlashlightKeyPressed','OnZoomOutPressed','OnZoomInPressed')),@('DeathWrench-FPSSpectate','FPSSpectate.dll','FPSSpectate.Patches.FPSSpectatePatch',@('LateUpdate')))) {
        $targetPath=(Get-ChildItem -LiteralPath (Join-Path $BepRoot ('plugins\'+$target[0])) -Recurse -File -Filter $target[1]).FullName
        $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($targetPath)
        try { foreach ($method in $target[3]) { if (@($assembly.MainModule.GetType($target[2]).Methods | Where-Object Name -eq $method).Count -ne 1) { throw "Ghost compatibility target missing or ambiguous: $method" } } }
        finally { $assembly.Dispose() }
    }
    $revival = Get-Content -LiteralPath (Join-Path $BepRoot 'config\NightOfTheLivingMimic.cfg') -Raw
    foreach ($setting in @('Percent Chance = 40','Continuous = false','Masked Turn Back = false','Masked Respawn Once On Death = true','Chaos = false')) {
        if (!$revival.Contains($setting)) { throw "Balanced revival setting missing: $setting" }
    }
    $mimicBalance = Get-Content -LiteralPath (Join-Path $BepRoot 'config\cega.company.mimicbalance.cfg') -Raw
    foreach ($setting in @('MinimumMaskedWeight = 14','NaturalMaskedLimit = 3')) {
        if (!$mimicBalance.Contains($setting)) { throw "Balanced natural mimic setting missing: $setting" }
    }
    $graphics = Get-Content -LiteralPath (Join-Path $BepRoot 'config\HDLCPatch.cfg') -Raw
    if ($graphics -notmatch '(?m)^DisableResolutionConfig\s*=\s*true\s*$' -or $graphics -notmatch '(?m)^EnableResolutionOverride\s*=\s*false\s*$') { throw 'Only ResolutionAdjust may control render resolution.' }
    if ($graphics -notmatch '(?m)^AAMode\s*=\s*SMAA\s*$') { throw 'SMAA graphics preset missing.' }
    $songs = @(Get-ChildItem -LiteralPath (Join-Path $BepRoot 'plugins\CEGABackgroundMusic\Tracks') -Filter '*.mp3' -File)
    if ($songs.Count -ne 54) { throw 'Minecraft music pack must contain all 54 tracks.' }
    if ($songs.Name -notcontains 'Equinoxe.mp3' -or $songs.Name -notcontains 'Oxygene.mp3' -or
        $songs.Name -match '\uFFFD') { throw 'Invalid Minecraft background track names.' }
    if (Test-Path -LiteralPath (Join-Path $BepRoot 'plugins\Lodgercat-Minecraft_Boombox\Custom Songs')) { throw 'Minecraft songs must not remain in the boombox content folder.' }
    if (Test-Path -LiteralPath (Join-Path $BepRoot 'Custom Songs\Boombox Music')) { throw 'Boombox music override must not be installed.' }
    $suits = @(Get-ChildItem -LiteralPath (Join-Path $BepRoot 'plugins\x753-More_Suits\moresuits') -Filter '*.png' -File)
    if ($suits.Count -lt 9) { throw 'Default More Suits textures are missing.' }
    $patchers = Join-Path $BepRoot 'patchers'
    $managed = @()
    foreach ($file in @(Get-ChildItem -LiteralPath $patchers -Recurse -Filter '*.dll' -File)) {
        try {
            $identity = [Reflection.AssemblyName]::GetAssemblyName($file.FullName)
        } catch [BadImageFormatException] { continue }
        $managed += [pscustomobject]@{Name=$identity.Name; Version=$identity.Version; Path=$file.FullName}
    }
    foreach ($group in @($managed | Group-Object Name)) {
        if ($group.Count -gt 1) { throw ("Duplicate patcher assembly: " + $group.Name + ' | ' + (($group.Group | ForEach-Object { $_.Path }) -join '; ')) }
    }
    $fixes = @($managed | Where-Object Name -eq 'FixPluginTypesSerialization')
    if ($fixes.Count -ne 1) { throw 'Expected exactly one FixPluginTypesSerialization assembly.' }
    $injection = @($managed | Where-Object Name -eq 'MonkeyInjectionLibrary')
    if ($injection.Count -ne 1 -or $injection[0].Version -lt [version]'1.0.3.0') { throw 'InjectionLibrary assembly must be version 1.0.3 or newer.' }
    if (Get-ChildItem -LiteralPath (Join-Path $BepRoot 'plugins') -Recurse -Filter 'winhttp.dll' -File) { throw 'Nested loader found inside plugins.' }
    Write-Host 'VALIDATED: Cega fixes, compatibility presets and repaired Casino v81 API; previous content retained.' -ForegroundColor Green
}

function Test-CegaPolicy {
    $oldLoaderBlocked = $false
    try { Resolve-CegaPackage 'CodeEnder-Custom_Boombox_Fix-1.2.4' | Out-Null } catch { $oldLoaderBlocked = $true }
    if (!$oldLoaderBlocked) { throw 'Obsolete boombox loader self-test failed.' }
    if ((Resolve-CegaPackage 'bbepis-BepInExPack-5.4.2121') -ne 'BepInEx-BepInExPack-5.4.2305') { throw 'Loader alias self-test failed.' }
    if ((Resolve-CegaPackage 'mattymatty-MonkeyInjectionLibrary-1.0.2') -ne 'mattymatty-MonkeyInjectionLibrary-1.0.3') { throw 'InjectionLibrary pin self-test failed.' }
    $blocked = $false
    try { Resolve-CegaPackage 'pseudopulse-SeekersPatcher-1.3.7' | Out-Null } catch { $blocked = $true }
    if (!$blocked) { throw 'Wrong-game package self-test failed.' }
    Write-Host 'SELF-TEST OK: Cega dependency compatibility rules.' -ForegroundColor Green
}
