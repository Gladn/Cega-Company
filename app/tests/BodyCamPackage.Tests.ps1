# Verify the stock OpenBodyCams preset without launching Lethal Company.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$extras = Join-Path $root 'app\extras\BepInEx'
$old = Join-Path $extras 'plugins\CEGABodyCam\CEGABodyCam.dll'
if (Test-Path -LiteralPath $old) { throw 'Legacy CEGA Body Cam render DLL is still packaged.' }

$lock = @(Get-Content -LiteralPath (Join-Path $root 'app\MODS-LOCK.txt') |
    ForEach-Object { $_.Trim() })
if ($lock -notcontains 'Zaggy1024-OpenBodyCams-3.0.13') {
    throw 'Original OpenBodyCams 3.0.13 is no longer pinned.'
}

$configPath = Join-Path $extras 'config\Zaggy1024.OpenBodyCams.cfg'
if (!(Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw 'Stock OpenBodyCams configuration is missing.'
}
$config = Get-Content -LiteralPath $configPath -Raw
$shipSections = [regex]::Matches($config,
    '(?ms)^\[ShipUpgrade\][^\r\n]*\r?\n(?<body>.*?)(?=^\[|\z)')
if ($shipSections.Count -ne 1) { throw 'Expected exactly one [ShipUpgrade] section.' }
$shipBody = $shipSections[0].Groups['body'].Value
if ($shipBody -notmatch '(?m)^Enabled\s*=\s*false\s*$') {
    throw 'Stock OpenBodyCams must not require antenna purchase.'
}
if ($config -notmatch '(?m)^LastConfigVersion\s*=\s*3\.0\.13\s*$') {
    throw 'Pinned camera version and config migration marker disagree.'
}
foreach ($rule in @(
    '(?m)^EnableCamera\s*=\s*true\s*$',
    '(?m)^Mode\s*=\s*Head\s*$',
    '(?m)^HorizontalResolution\s*=\s*320\s*$',
    '(?m)^Framerate\s*=\s*20\s*$',
    '(?m)^RenderDistance\s*=\s*25\s*$',
    '(?m)^DisableCameraWhileTargetIsOnShip\s*=\s*false\s*$'
)) {
    if ($config -notmatch $rule) { throw "Stock camera preset mismatch: $rule" }
}

foreach ($relative in @('app\Presets.ps1','app\source\mod-descriptions.json','Lethal_Company_Mods.md')) {
    $source = Get-Content -LiteralPath (Join-Path $root $relative) -Raw
    if ($source -match 'CEGABodyCam|CEGA Body Cam') {
        throw "Retired CEGA Body Cam still declared in $relative"
    }
}
$null = Get-Content -LiteralPath (Join-Path $root 'app\source\mod-descriptions.json') -Raw | ConvertFrom-Json
Write-Host 'PASS: stock OpenBodyCams installed with camera enabled and no antenna purchase.'
