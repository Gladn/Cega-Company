param([string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data\Managed'
$core=Join-Path $root 'BepInEx\core'
if (!(Test-Path -LiteralPath (Join-Path $core 'BepInEx.dll'))) { throw 'Run Build.ps1 -BuildOnly first to obtain the BepInEx compiler references.' }
$destination=Join-Path $root 'extras\BepInEx\plugins\CEGAChristmas'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references=@('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','Unity.Netcode.Runtime.dll','Unity.Collections.dll','Assembly-CSharp.dll') | ForEach-Object { '/reference:'+(Join-Path $managed $_) }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$sources=@(Join-Path $PSScriptRoot 'CEGAChristmas.cs'), (Join-Path $PSScriptRoot 'CEGAChristmasPlugin.cs')
& $compiler /nologo /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+(Join-Path $destination 'CEGAChristmas.dll')) ('/reference:'+(Join-Path $core 'BepInEx.dll')) @references @sources
if ($LASTEXITCODE -ne 0) { throw 'Christmas compilation failed.' }
