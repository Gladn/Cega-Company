param([string]$GamePath)
# A LOCAL test installer for the spectator bridge; no full modpack reinstall.
# Run only with Lethal Company closed. Backs up any earlier bridge.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game = Find-LethalCompany $GamePath
Assert-GameClosed $game

$core = Join-Path $game 'BepInEx\core'
$plugins = Join-Path $game 'BepInEx\plugins'
$managed = Join-Path $game 'Lethal Company_Data\Managed'
if (!(Test-Path -LiteralPath $plugins -PathType Container)) { throw 'BepInEx plugins not installed.' }
$stock = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter 'OpenBodyCams.dll')
$stockMoved = @()
if (@(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter 'CEGABodyCam.dll').Count) {
    throw 'Remove old CEGA Body Cam render-patching DLL before this test.'
}
foreach ($dll in @('BepInEx.dll', '0Harmony.dll')) {
    if (!(Test-Path -LiteralPath (Join-Path $core $dll))) { throw "Required BepInEx reference missing: $dll" }
}
$refs = @('mscorlib.dll', 'netstandard.dll','System.dll','System.Core.dll',
          'UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.InputLegacyModule.dll','Unity.Netcode.Runtime.dll','Assembly-CSharp.dll') |
    ForEach-Object {
        $p = Join-Path $managed $_
        if (!(Test-Path -LiteralPath $p)) { throw "Required game reference missing: $p" }
        '/reference:' + $p
    }

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows C# compiler not found.' }
$stamp = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8)
$stage = Join-Path $plugins ('CEGASpectator-stage-' + $stamp)
$target = Join-Path $plugins 'CEGASpectatorBodyCam'
$backup = Join-Path (Split-Path -Parent $game) ('LethalCompany-ModBackups\BodyCamSpectator-' + $stamp)
foreach ($p in @($plugins,$target,$stage)) {
    if ((Test-Path -LiteralPath $p) -and ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Refusing to replace a symlink/junction: $p"
    }
}
New-Item -ItemType Directory -Force -Path $stage | Out-Null
$out = Join-Path $stage 'CEGASpectatorBodyCam.dll'
$oldSaved = $false
$installed = $false
try {
    $arguments = @('/nologo','/noconfig','/nostdlib+','/target:library','/optimize+',
        ('/out:' + $out),
        ('/reference:' + (Join-Path $core 'BepInEx.dll')),
        ('/reference:' + (Join-Path $core '0Harmony.dll'))) +
        $refs +
        @((Join-Path $PSScriptRoot 'CEGASpectatorFeedPolicy.cs'),(Join-Path $PSScriptRoot 'CEGASpectatorBodyCam.cs'))
    & $compiler @arguments
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $out -PathType Leaf)) {
        throw 'Spectator camera DLL compilation failed. The game was not changed.'
    }

    Assert-GameClosed $game
    if (Test-Path -LiteralPath $target) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $backup) | Out-Null
        Move-Item -LiteralPath $target -Destination $backup -ErrorAction Stop
        $oldSaved = $true
    }
    try {
        foreach ($dll in $stock) {
            $saved = Join-Path ($backup + '-stock') ([guid]::NewGuid().ToString('N') + '-OpenBodyCams.dll')
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $saved) | Out-Null
            Move-Item -LiteralPath $dll.FullName -Destination $saved -ErrorAction Stop
            $stockMoved += @{ Original = $dll.FullName; Saved = $saved }
        }
        Move-Item -LiteralPath $stage -Destination $target -ErrorAction Stop
        $installed = $true
    }
    catch {
        foreach ($entry in $stockMoved) { Move-Item -LiteralPath $entry.Saved -Destination $entry.Original -ErrorAction Stop }
        if ($oldSaved -and !(Test-Path -LiteralPath $target)) {
            Move-Item -LiteralPath $backup -Destination $target -ErrorAction Stop
        }
        throw
    }
    Write-Host "INSTALLED TEST BRIDGE: $target" -ForegroundColor Green
    if ($oldSaved) { Write-Host "Previous test bridge backup: $backup" }
    foreach ($entry in $stockMoved) { Write-Host "Stock backup: $($entry.Saved) -> $($entry.Original)" }
    Write-Host 'Standalone CEGA installed; stock OpenBodyCams DLLs backed up outside game.'
    Write-Host 'TEST: die while playing solo, then spectate while crew is alive, then respawn.'
}
finally {
    if (!$installed -and (Test-Path -LiteralPath $stage)) {
        Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction Stop
    }
}
