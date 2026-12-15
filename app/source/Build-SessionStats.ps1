param([string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data/Managed'
$core=Join-Path $root 'BepInEx/core'
$destination=Join-Path $root 'extras/BepInEx/plugins/CEGASessionStats'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references=@('Newtonsoft.Json.dll','mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','Assembly-CSharp.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','Unity.Netcode.Runtime.dll') |
    ForEach-Object { '/reference:'+(Join-Path $managed $_) }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
& $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+(Join-Path $destination 'CEGASessionStats.dll')) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) @references (Join-Path $PSScriptRoot 'CEGADiagnosticPreferences.cs') (Join-Path $PSScriptRoot 'CEGASessionReportProjection.cs') (Join-Path $PSScriptRoot 'CEGASessionStatsArchive.cs') (Join-Path $PSScriptRoot 'CEGASessionStats.cs')
if ($LASTEXITCODE -ne 0) { throw 'Session stats compilation failed.' }
