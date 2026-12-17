# Verify the standalone spectator camera package without launching Lethal Company.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$extras = Join-Path $root 'app\extras\BepInEx'
$old = Join-Path $extras 'plugins\CEGABodyCam\CEGABodyCam.dll'
if (Test-Path -LiteralPath $old) { throw 'Legacy CEGA Body Cam render DLL is still packaged.' }
$stockConfig = Join-Path $extras 'config\Zaggy1024.OpenBodyCams.cfg'
if (Test-Path -LiteralPath $stockConfig) { throw 'Stock OpenBodyCams configuration is still packaged.' }

foreach ($list in @('app\mods.txt','app\MODS-LOCK.txt')) {
    if ((Get-Content -LiteralPath (Join-Path $root $list) -Raw) -match 'Zaggy1024-OpenBodyCams-') {
        throw "Stock OpenBodyCams is still declared in $list"
    }
}

$configPath = Join-Path $extras 'config\cega.company.bodycamspectator.cfg'
if (!(Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw 'Spectator camera configuration is missing.'
}
$config = Get-Content -LiteralPath $configPath -Raw
foreach ($rule in @(
    '(?m)^EnableCamera\s*=\s*true\s*$',
    '(?m)^Resolution\s*=\s*320\s*$',
    '(?m)^Framerate\s*=\s*20\s*$',
    '(?m)^RenderDistance\s*=\s*25\s*$',
    '(?m)^DisableCameraWhileTargetIsOnShip\s*=\s*false\s*$'
)) {
    if ($config -notmatch $rule) { throw "Spectator camera preset mismatch: $rule" }
}

$null = Get-Content -LiteralPath (Join-Path $root 'app\source\mod-descriptions.json') -Raw | ConvertFrom-Json
Write-Host 'PASS: standalone spectator camera preset is packaged and stock OpenBodyCams is not.'
