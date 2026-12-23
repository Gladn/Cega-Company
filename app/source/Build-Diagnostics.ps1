param([string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data/Managed'
$core=Join-Path $root 'BepInEx/core'
$destination=Join-Path $root 'extras/BepInEx/plugins/CEGADiagnostics'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references=@('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','System.IO.Compression.dll','Assembly-CSharp.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','Unity.Netcode.Runtime.dll') |
    ForEach-Object { '/reference:'+(Join-Path $managed $_) }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
& $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+(Join-Path $destination 'CEGADiagnostics.dll')) ('/reference:'+(Join-Path $core 'BepInEx.dll')) @references (Join-Path $PSScriptRoot 'CEGADiagnosticPreferences.cs') (Join-Path $PSScriptRoot 'CEGAFrameTime.cs') (Join-Path $PSScriptRoot 'CEGADiagnosticContract.cs') (Join-Path $PSScriptRoot 'CEGADiagnosticsText.cs') (Join-Path $PSScriptRoot 'CEGASessionFilePublisher.cs') (Join-Path $PSScriptRoot 'CEGADiagnosticsQueue.cs') (Join-Path $PSScriptRoot 'CEGADiagnostics.cs') (Join-Path $PSScriptRoot 'CEGARoundEvidence.cs')
if ($LASTEXITCODE -ne 0) { throw 'Diagnostics compilation failed.' }
