param([string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data\Managed'
$core=Join-Path $root 'BepInEx\core'
$destination=Join-Path $root 'extras\BepInEx\plugins\CEGARussianFont'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references=@('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.TextCoreFontEngineModule.dll','Unity.TextMeshPro.dll') | ForEach-Object { '/reference:'+(Join-Path $managed $_) }
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+(Join-Path $destination 'CEGARussianFont.dll')) ('/reference:'+(Join-Path $core 'BepInEx.dll')) @references (Join-Path $PSScriptRoot 'CEGARussianFont.cs')
if ($LASTEXITCODE -ne 0) { throw 'Russian font compilation failed.' }
