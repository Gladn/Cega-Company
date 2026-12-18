param([string]$GamePath)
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
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString() + '.dll')
$refs = @('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.TextCoreFontEngineModule.dll','Unity.TextMeshPro.dll','UnityEngine.AudioModule.dll','UnityEngine.ParticleSystemModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.AIModule.dll','Unity.Netcode.Runtime.dll','Assembly-CSharp.dll') | ForEach-Object { '/reference:' + (Join-Path $managed $_) }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'source/CEGA.RuntimeFixes') -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object FullName)
try {
    & $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+$stage) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) ('/reference:'+$loader[0].FullName) @refs @sources
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $stage)) { throw 'Compilation failed; installed game unchanged.' }
    Assert-GameClosed $game
    Copy-Item -LiteralPath $stage -Destination $target -Force
    $logPath = Join-Path $profile 'BepInEx/LogOutput.log'
    if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force }
    Write-Host "TEST RuntimeFixes 1.3.15 prepared: $profile"
    Write-Host "Logs: $logPath"
    Write-Host 'Normal Steam installation untouched. Unity saves may be shared.'
    Write-Host 'Launch the copied executable manually only after preparation succeeds.'
    Write-Host (Join-Path $profile 'Lethal Company.exe')
    Write-Host 'Steam launch redirection and shared saves are not verified; do not enter a save during this startup test.'
} finally { if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Force } }
