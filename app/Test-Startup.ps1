param([string]$GamePath, [switch]$PrepareOnly)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AutoInstall.ps1')
$game = Find-LethalCompany $GamePath
Assert-GameClosed $game
# Use a fresh physical copy for each preparation; never write to Steam.
$profile = Join-Path ([IO.Path]::GetTempPath()) ('CEGA-Startup-' + [guid]::NewGuid().ToString('N'))
$sourceItems = @(Get-ChildItem -LiteralPath $game -Force -Recurse)
if (@($sourceItems | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw 'Source contains reparse points; refusing unsafe copy.' }
New-Item -ItemType Directory -Path $profile | Out-Null
& robocopy.exe $game $profile /E /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP
if ($LASTEXITCODE -ge 8) { throw "Profile copy failed: $profile" }
$plugins = Join-Path $profile 'BepInEx/plugins'
$matches = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter CEGARuntimeFixes.dll)
$loader = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter LethalLevelLoader.dll)
if ($matches.Count -ne 1 -or $loader.Count -ne 1) { throw 'Expected exactly one RuntimeFixes and LethalLevelLoader DLL.' }
$target = $matches[0].FullName

$core = Join-Path $profile 'BepInEx/core'
$managed = Join-Path $profile 'Lethal Company_Data/Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$stage = Join-Path $profile ([guid]::NewGuid().ToString() + '.dll')
$refs = @('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.TextCoreFontEngineModule.dll','Unity.TextMeshPro.dll','UnityEngine.AudioModule.dll','UnityEngine.ParticleSystemModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.AIModule.dll','Unity.Netcode.Runtime.dll','Assembly-CSharp.dll') | ForEach-Object { '/reference:' + (Join-Path $managed $_) }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'source/CEGA.RuntimeFixes') -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object FullName)
try {
    & $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+$stage) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) ('/reference:'+$loader[0].FullName) @refs @sources
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $stage)) { throw 'Compilation failed; installed game unchanged.' }
    Assert-GameClosed $game
    $expectedHash = (Get-FileHash -LiteralPath $stage -Algorithm SHA256).Hash
    Copy-Item -LiteralPath $stage -Destination $target -Force
    # Native splash experiment: exact known Unity asset revision, isolated copy only.
    $data = Join-Path $profile 'Lethal Company_Data'
    $settings = Join-Path $data 'globalgamemanagers'
    $assets = Join-Path $data 'globalgamemanagers.assets'
    $originalHash = '7FD137F06F804676F067E8711D6279B22E597609ED557481EE9E4F55BD8316AC'
    $patchedHash = 'EF142CFD09327FE1EE822E1014CAC755276A8940757C9F9B6CBFB3E6BC4F0CD6'
    if ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -ne $originalHash) { throw 'Unsupported Unity settings revision; test not launched.' }
    if ((Get-FileHash -LiteralPath $assets -Algorithm SHA256).Hash -ne 'E77889B3B804695A55DC572DB13DA2E94DB37253DF0782F87F30DD9A46358CFB') { throw 'Unsupported Unity assets revision; test not launched.' }
    $bytes = [IO.File]::ReadAllBytes($settings)
    [Array]::Copy($bytes,1572,$bytes,1540,648)
    [Array]::Clear($bytes,2188,32)
    [Array]::Copy([BitConverter]::GetBytes([int]1),0,$bytes,1520,4)
    [Array]::Copy([BitConverter]::GetBytes([int]844),0,$bytes,504,4)
    $candidate = $settings + '.cega-stage'
    try {
        [IO.File]::WriteAllBytes($candidate,$bytes)
        if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ne $patchedHash) { throw 'Splash candidate hash mismatch.' }
        $backup = $settings + '.cega-original'
        [IO.File]::Replace($candidate,$settings,$backup)
        if ((Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash -ne $originalHash) { throw 'Splash backup hash mismatch.' }
        if ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -ne $patchedHash) { throw 'Splash activation hash mismatch.' }
    } finally { if (Test-Path -LiteralPath $candidate) { Remove-Item -LiteralPath $candidate -Force } }
    if ((Get-FileHash -LiteralPath (Join-Path $game 'Lethal Company_Data/globalgamemanagers') -Algorithm SHA256).Hash -ne $originalHash) { throw 'Original settings changed; test not launched.' }
    Write-Host 'Native splash candidate verified: three entries reduced to one.'
    Write-Warning 'PHOTOSENSITIVITY WARNING: This game contains flashing lights that may trigger seizures.'
    $logPath = Join-Path $profile 'BepInEx/LogOutput.log'
    if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }
    Write-Host "TEST RuntimeFixes 1.3.28 prepared: $profile"
    Write-Host "Logs: $logPath"
    Write-Host 'Normal Steam installation untouched. Unity saves may be shared.'
    Write-Host 'Steam launch redirection and shared saves are not verified; do not enter a save during this startup test.'
} finally { if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Force } }
# Only the player-invoked launcher starts the game; fixture checks use -PrepareOnly.
if ($PrepareOnly) { return }
Assert-GameClosed $game
$exe = Join-Path $profile 'Lethal Company.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Test executable missing.' }
if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $expectedHash) { throw 'Test DLL verification failed.' }
if ((Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -ne $patchedHash) { throw 'Splash verification failed before launch.' }
Write-Host "Launching isolated test: $exe"
$playerLog = Join-Path $profile 'Player.log'
Write-Host "Unity log: $playerLog"
$process = Start-Process -FilePath $exe -WorkingDirectory $profile -ArgumentList ('-logFile "' + $playerLog + '"') -PassThru
Write-Host "Started process ID: $($process.Id). Verify the test log appears at $logPath"
