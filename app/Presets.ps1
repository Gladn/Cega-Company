function Apply-CegaPresets([string]$BepRoot) {
    $files = @(
        'config\mattymatty.MattyFixes.cfg',
        'config\uk.1a3.lethalfixes.cfg',
        'config\butterystancakes.lethalcompany.butteryfixes.cfg',
        'config\com.github.teamxiaolan.dawnlib.cfg',
        'config\com.xmods.lethalmoonunlocks.cfg',
        'config\com.github.darmuh.LethalConstellations.cfg',
        'config\LethalConstellations_Generated.cfg',
        'plugins\CEGASessionStats\CEGASessionStats.dll',
        'plugins\CEGADiagnostics\CEGADiagnostics.dll',
        'config\cega.company.diagnostics.cfg',
        'config\mborsh.WiderShipMod.cfg',
        'config\TestAccount666.ShipWindows.cfg',
        'config\CelestialTint.cfg',
        'config\MelanieMelicious.furniturePack0.cfg',
        'config\com.insanitymod.lethalcompany.cfg',
        'config\MoreScreams.cfg',
        'config\org.lethalcompanymodding.shipinventoryupdated.cfg',
        'plugins\LethalCompanyModding-ShipInventoryUpdated\Languages\ru.json',
        'plugins\CEGARuntimeFixes\CEGARuntimeFixes.dll',
        'config\TestAccount666.GoodItemScan.cfg',
        'config\AutoTranslatorConfig.ini',
        'config\Translation\ru\Text\CegaCompany.txt',
        'config\cega-russian-text.json',
        'config\com.github.biodiversitylc.Biodiversity.cfg',
        'plugins\CEGARussianFont\CEGARussianFont.dll',
        'config\FlipMods.BetterStamina.cfg',
        'config\cega.company.bodycamspectator.cfg',
        'config\mrgrm7.LethalCasino.cfg',
        'config\cega.company.backgroundmusic.cfg',
        'config\LightBat.cfg',
        'config\LethalSponge.cfg',
        'config\coderCleric.Poltergeist.cfg',
        'config\poltergeist.addon.possession.cfg',
        'config\FlipMods.TooManyEmotes.cfg',
        'plugins\CEGAGhostCompatibility\CEGAGhostCompatibility.dll',
        'config\com.y4ngz.company.cfg',
        'config\thej01.lc.FearOverhauled.cfg',
        'config\nine78.companyrnd.cfg',
        'plugins\CEGAFearCompatibility\CEGAFearCompatibility.dll',
        'config\com.fumiko.CullFactory.cfg',
        'config\butterystancakes.lethalcompany.maskfixes.cfg',
        'config\mattymatty.AdditionalNetworking.cfg',
        'config\Zaggy1024.SmartEnemyPathfinding.cfg',
        'config\5Bit.FPSSpectate.cfg',
        'config\SpectateEnemy.cfg',
        'config\mrov.WeatherRegistry.cfg',
        'config\cega.company.christmas.cfg',
        'config\HQ_Team.abandonedcompanyassets.cfg',
        'config\sparble.slendermanmod.cfg',
        'config\daniel.lethalcompany.snowday.cfg',
        'config\butterystancakes.lethalcompany.snowyholidaydropship.cfg',
        'config\rkadery.ChristmasTreeDecor.cfg',
        'plugins\CEGAChristmas\CEGAChristmas.dll',
        'config\zigzag.legendweathers.cfg',
        'config\x753.Peepers.cfg',
        'config\nomnomab.rollinggiant.cfg',
        'config\ALAN_TEAM.SkinwalkersCompat.cfg',
        'config\VirusTLNR.LethalIntelligence.cfg',
        'config\NightOfTheLivingMimic.cfg',
        'config\ShaosilGaming.GeneralImprovements.cfg',
        'config\cega.company.mimicbalance.cfg',
        'plugins\CEGAMimicBalance\CEGAMimicBalance.dll',
        'plugins\CEGAUncanny\CEGAUncanny.dll',
        'plugins\CEGAShlyopok\CEGAShlyopok.dll',
        'plugins\CEGASoloAdmin\CEGASoloAdmin.dll',
        'plugins\CEGABaboonVoice\CEGABaboonVoice.dll',
        'config\HDLCPatch.cfg',
        'config\Miles.ResolutionAdjust.cfg',
        'plugins\CEGABackgroundMusic\CEGABackgroundMusic.dll',
        'plugins\CEGACompany\CEGACompany.dll',
        'plugins\CEGACompany\cega-company.png'
    )
    foreach ($relative in $files) {
        $source = Join-Path (Join-Path $base 'extras\BepInEx') $relative
        if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Cega preset is missing: $relative" }
        $target = Join-Path $BepRoot $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath $source -Destination $target -Force -ErrorAction Stop
    }
    # Use the music archive only as background content. It must never be scanned
    # as a boombox content pack or replace the boombox's normal track list.
    $sourceSongs = Join-Path $BepRoot 'plugins\Lodgercat-Minecraft_Boombox\Custom Songs'
    $backgroundSongs = Join-Path $BepRoot 'plugins\CEGABackgroundMusic\Tracks'
    $rootPrefix = [IO.Path]::GetFullPath($BepRoot).TrimEnd('\') + '\'
    foreach ($path in @($sourceSongs, $backgroundSongs)) {
        if (![IO.Path]::GetFullPath($path).StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw "Unsafe music destination: $path" }
        if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Music path is a link: $path" }
    }
    if (!(Test-Path -LiteralPath $sourceSongs -PathType Container)) { throw 'Minecraft source tracks are missing.' }
    if (Test-Path -LiteralPath $backgroundSongs) { throw 'Background track destination must be empty before publishing.' }
    Move-Item -LiteralPath $sourceSongs -Destination $backgroundSongs -ErrorAction Stop
    Repair-CegaBackgroundTrackNames $backgroundSongs
    Write-Host 'Cega presets applied: rare dangerous weather, moderate creatures, balanced mimics; previous CEGA features retained.'
}

function Repair-CegaBackgroundTrackNames([string]$Folder) {
    # The two CP437 names in Minecraft_Boombox 1.0.1 lack the UTF-8 ZIP flag.
    # Both extractors can substitute U+FFFD. Unity fails to reopen those file URLs.
    foreach ($track in Get-ChildItem -LiteralPath $Folder -File -Filter '*.mp3') {
        $name = switch -Regex ($track.Name) {
            '^[^\x00-\x7F]quinoxe\.mp3$' { 'Equinoxe.mp3' }
            '^Oxyg[^\x00-\x7F]ne\.mp3$' { 'Oxygene.mp3' }
        }
        if ($name) { Rename-Item -LiteralPath $track.FullName -NewName $name -ErrorAction Stop }
    }
}
