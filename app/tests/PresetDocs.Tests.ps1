param([string]$ReleaseRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$ReleaseRoot = (Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$documentRoot = $ReleaseRoot
if ((Split-Path -Leaf $ReleaseRoot) -eq 'app' -and (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $ReleaseRoot) 'START.cmd'))) {
    $documentRoot = Split-Path -Parent $ReleaseRoot
}
function Assert-True($Condition, [string]$Message) { if (!$Condition) { throw $Message } }

$cfgPath = Join-Path $ReleaseRoot 'extras/BepInEx/config/TestAccount666.GoodItemScan.cfg'
$settings = @{}
foreach ($line in @(Get-Content -LiteralPath $cfgPath)) {
    if ($line -match '^\s*([^#\[=][^=]*?)\s*=\s*(.*?)\s*$') { $settings[$Matches[1].Trim()] = $Matches[2].Trim() }
}
$keys = @(
    'Scan Node Delay', 'Hold To Scan', 'Use Cache', 'Scan Nodes Hard Limit', 'Update Scan Node Text',
    'Scan Node Update Timer', 'SCRAP Appear Animation Speed', 'SCRAP Disappear Animation Speed', 'Total Add Wait Multiplier'
)
$phrases = foreach ($key in $keys) {
    if (!$settings.ContainsKey($key)) { throw "Preset is missing $key" }
    '{0} = {1}' -f $key, $settings[$key]
}
$catalog = Get-Content -LiteralPath (Join-Path $ReleaseRoot 'source/mod-descriptions.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$description = [string]$catalog.packages.'TestAccount666-GoodItemScan'.description
$configuration = Get-Content -LiteralPath (Join-Path $ReleaseRoot 'CONFIGURATION.md') -Raw -Encoding UTF8
$modList = Get-Content -LiteralPath (Join-Path $documentRoot 'Lethal_Company_Mods.md') -Raw -Encoding UTF8
foreach ($phrase in $phrases) {
    foreach ($pair in @(@('mod-descriptions.json', $description), @('CONFIGURATION.md', $configuration), @('Lethal_Company_Mods.md', $modList))) {
        Assert-True ($pair[1].Contains($phrase)) "$($pair[0]) does not contain the preset value: $phrase"
    }
}
Assert-True ($modList.Contains($description)) 'Mod list was not generated from mod-descriptions.json.'

$current = @(
    (Join-Path $documentRoot 'README.md'),
    (Join-Path $documentRoot 'Lethal_Company_Mods.md'),
    (Join-Path $ReleaseRoot 'MODS.md'),
    (Join-Path $ReleaseRoot 'CONFIGURATION.md'),
    (Join-Path $ReleaseRoot 'source/mod-descriptions.json'),
    (Join-Path $ReleaseRoot 'version.json')
)
foreach ($path in $current) {
    $text = Get-Content -LiteralPath $path -Raw -Encoding UTF8
    Assert-True ($text -notmatch 'Lite ZIP|Lite-архив|CegaCompany-Lite') "Current document still mentions a Lite archive: $path"
}
$version = Get-Content -LiteralPath (Join-Path $ReleaseRoot 'version.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Assert-True ($version.assetName -eq 'CegaCompany.zip') 'Release manifest asset is not CegaCompany.zip.'
$names = Get-Content -LiteralPath (Join-Path $ReleaseRoot 'extras/BepInEx/config/ShaosilGaming.GeneralImprovements.cfg') -Raw -Encoding UTF8
foreach ($phrase in @('HidePlayerNames = true', 'MaskedEntitiesShowPlayerNames = false', 'MaskedPlayersAppearAliveOnMonitors = true', 'MaskedEntitiesCopyPlayerLooks = None', 'MaskedEntitiesWearMasks = false', 'MaskedEntitiesReachTowardsPlayer = false')) {
    Assert-True ($names.Contains($phrase)) "GeneralImprovements preset is missing: $phrase"
    Assert-True ($configuration.Contains($phrase)) "CONFIGURATION.md is missing: $phrase"
}
Assert-True ($modList.Contains('HidePlayerNames = true')) 'Mod list does not say player names are hidden.'
Write-Host 'PASS: GoodItemScan preset matches the description, settings and mod list; current documents do not mention a Lite archive.'
