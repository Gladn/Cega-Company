param([string]$GamePath,[switch]$NoLaunch,[switch]$Restore)
$ErrorActionPreference = 'Stop'
try {
    $app = Join-Path $PSScriptRoot 'app'
    . (Join-Path $app 'AutoInstall.ps1')
    $game = Find-LethalCompany $GamePath
    Assert-GameClosed $game
    $plugins = Join-Path $game 'BepInEx/plugins'
    $matches = @(Get-ChildItem -LiteralPath $plugins -Filter CEGAMimicBalance.dll -File -Recurse)
    if ($matches.Count -ne 1) { throw 'Expected exactly one installed CEGAMimicBalance.dll. Install CEGA first.' }
    $target = $matches[0].FullName
    $backup = $target + '.voice-test.bak'
    if ($Restore) {
        if (!(Test-Path -LiteralPath $backup)) { throw 'No test backup found.' }
        Copy-Item -LiteralPath $backup -Destination $target -Force
        Write-Host 'Original DLL restored.'
        exit 0
    }
    $core = Join-Path $app 'BepInEx/core'
    New-Item -ItemType Directory -Path $core -Force | Out-Null
    foreach ($name in @('BepInEx.dll','0Harmony.dll')) {
        Copy-Item -LiteralPath (Join-Path $game ('BepInEx/core/' + $name)) -Destination (Join-Path $core $name) -Force
    }
    & (Join-Path $app 'source/Build-MimicBalance.ps1') -GamePath $game
    $built = Join-Path $app 'extras/BepInEx/plugins/CEGAMimicBalance/CEGAMimicBalance.dll'
    if (!(Test-Path -LiteralPath $built -PathType Leaf)) { throw 'Compiled DLL missing.' }
    if (!(Test-Path -LiteralPath $backup)) { Copy-Item -LiteralPath $target -Destination $backup }
    Copy-Item -LiteralPath $built -Destination $target -Force
    Write-Host "Creature voice test installed: $target"
    Get-FileHash -LiteralPath $target -Algorithm SHA256
    if (!$NoLaunch) { Start-Process 'steam://rungameid/1966720' }
    exit 0
} catch {
    Write-Host $_ -ForegroundColor Red
    exit 1
}
