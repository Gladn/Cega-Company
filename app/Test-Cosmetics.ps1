param([string]$GamePath)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AutoInstall.ps1')
$game = Find-LethalCompany $GamePath
Assert-GameClosed $game
$plugins = Join-Path $game 'BepInEx/plugins'
$matches = @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter CEGACompany.dll)
if ($matches.Count -ne 1) { throw 'Expected exactly one installed CEGACompany.dll.' }
$target = $matches[0].FullName
if (Test-Path -LiteralPath ($target + '.bak')) { throw 'Existing backup: restore or move it before another test.' }
$core = Join-Path $game 'BepInEx/core'
$managed = Join-Path $game 'Lethal Company_Data/Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString() + '.dll')
$refs = @('mscorlib.dll','netstandard.dll','System.dll','Assembly-CSharp.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','UnityEngine.ImageConversionModule.dll','Unity.TextMeshPro.dll') | ForEach-Object { '/reference:' + (Join-Path $managed $_) }
try {
    & $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+$stage) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) @refs (Join-Path $PSScriptRoot 'source/CEGACompany.cs')
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $stage)) { throw 'Compilation failed; installed game unchanged.' }
    Assert-GameClosed $game
    Copy-Item -LiteralPath $target -Destination ($target + '.bak')
    try { Copy-Item -LiteralPath $stage -Destination $target -Force }
    catch { Copy-Item -LiteralPath ($target + '.bak') -Destination $target -Force; throw }
    Write-Host "TEST Branding 1.0.5 installed: $target"
    Write-Host "Restore with game closed: copy $target.bak over $target"
    Write-Host "Logs: $game\BepInEx\LogOutput.log"
    if ((Read-Host 'Launch game via Steam? [y/N]') -eq 'y') { Start-Process 'steam://rungameid/1966720' }
} finally { if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Force } }
