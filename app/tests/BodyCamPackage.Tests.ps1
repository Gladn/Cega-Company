# Verify the stock OpenBodyCams rollback without launching the game.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$extras = Join-Path $root 'app\extras\BepInEx'
$old = Join-Path $extras 'plugins\CEGABodyCam\CEGABodyCam.dll'
if (Test-Path -LiteralPath $old) { throw 'Legacy CEGA Body Cam DLL is still packaged.' }

$lock = @(Get-Content -LiteralPath (Join-Path $root 'app\MODS-LOCK.txt') |
    ForEach-Object { $_.Trim() })
if ($lock -notcontains 'Zaggy1024-OpenBodyCams-3.0.13') {
    throw 'Original OpenBodyCams 3.0.13 is no longer pinned.'
}
$configPath = Join-Path $extras 'config\Zaggy1024.OpenBodyCams.cfg'
if (!(Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw 'OpenBodyCams configuration is missing.'
}
$config = Get-Content -LiteralPath $configPath -Raw
# Price = 0 alone does not bypass the purchase. The antenna unlockable must not be registered.
$shipSections = [regex]::Matches($config, '(?ms)^\[ShipUpgrade\][^\r\n]*\r?\n(?<body>.*?)(?=^\[|\z)')
if ($shipSections.Count -ne 1) { throw 'Expected exactly one [ShipUpgrade] section.' }
$shipBody = $shipSections[0].Groups['body'].Value
if ($shipBody -notmatch '(?m)^Enabled\s*=\s*false\s*foreach ($rule in @(
    '(?m)^EnableCamera = true\s*$',
    '(?m)^Mode = Head\s*$',
    '(?m)^HorizontalResolution = 320\s*$',
    '(?m)^Framerate = 20\s*$',
    '(?m)^RenderDistance = 25\s*$',
    '(?m)^DisableCameraWhileTargetIsOnShip = false\s*$'
)) {
    if ($config -notmatch $rule) { throw "Stock camera preset mismatch: $rule" }
}

foreach ($relative in @('app\Presets.ps1','app\source\mod-descriptions.json','Lethal_Company_Mods.md')) {
    $content = Get-Content -LiteralPath (Join-Path $root $relative) -Raw
    if ($content -match 'CEGABodyCam|CEGA Body Cam') {
        throw "Retired CEGA Body Cam is still declared in $relative"
    }
}
$null = Get-Content -LiteralPath (Join-Path $root 'app\source\mod-descriptions.json') -Raw | ConvertFrom-Json
Write-Host 'PASS: OpenBodyCams camera enabled immediately; no purchase, no antenna upgrade, no CEGA render hooks.'
) {
    throw 'Original OpenBodyCams would require antenna purchase. Set [ShipUpgrade] Enabled = false.'
}
# Verify migration will not silently restore the old default at startup.
if ($config -notmatch '(?m)^LastConfigVersion\s*=\s*3\.0\.13\s*foreach ($rule in @(
    '(?m)^EnableCamera = true\s*$',
    '(?m)^Mode = Head\s*$',
    '(?m)^HorizontalResolution = 320\s*$',
    '(?m)^Framerate = 20\s*$',
    '(?m)^RenderDistance = 25\s*$',
    '(?m)^DisableCameraWhileTargetIsOnShip = false\s*$'
)) {
    if ($config -notmatch $rule) { throw "Stock camera preset mismatch: $rule" }
}

foreach ($relative in @('app\Presets.ps1','app\source\mod-descriptions.json','Lethal_Company_Mods.md')) {
    $content = Get-Content -LiteralPath (Join-Path $root $relative) -Raw
    if ($content -match 'CEGABodyCam|CEGA Body Cam') {
        throw "Retired CEGA Body Cam is still declared in $relative"
    }
}
$null = Get-Content -LiteralPath (Join-Path $root 'app\source\mod-descriptions.json') -Raw | ConvertFrom-Json
Write-Host 'PASS: original OpenBodyCams pinned; CEGA Body Cam removed from the packaged presets.'
) {
    throw 'OpenBodyCams config migration version must match pinned 3.0.13.'
}
foreach ($rule in @(
    '(?m)^EnableCamera = true\s*$',
    '(?m)^Mode = Head\s*$',
    '(?m)^HorizontalResolution = 320\s*$',
    '(?m)^Framerate = 20\s*$',
    '(?m)^RenderDistance = 25\s*$',
    '(?m)^DisableCameraWhileTargetIsOnShip = false\s*$'
)) {
    if ($config -notmatch $rule) { throw "Stock camera preset mismatch: $rule" }
}

foreach ($relative in @('app\Presets.ps1','app\source\mod-descriptions.json','Lethal_Company_Mods.md')) {
    $content = Get-Content -LiteralPath (Join-Path $root $relative) -Raw
    if ($content -match 'CEGABodyCam|CEGA Body Cam') {
        throw "Retired CEGA Body Cam is still declared in $relative"
    }
}
$null = Get-Content -LiteralPath (Join-Path $root 'app\source\mod-descriptions.json') -Raw | ConvertFrom-Json
Write-Host 'PASS: original OpenBodyCams pinned; CEGA Body Cam removed from the packaged presets.'
