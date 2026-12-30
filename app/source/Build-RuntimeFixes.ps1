param([string]$GamePath)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game=Find-LethalCompany $GamePath
$managed=Join-Path $game 'Lethal Company_Data/Managed'
$core=Join-Path $root 'BepInEx/core'
$destination=Join-Path $root 'extras/BepInEx/plugins/CEGARuntimeFixes'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$references=@('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.UI.dll','UnityEngine.UIModule.dll','UnityEngine.TextRenderingModule.dll','UnityEngine.TextCoreFontEngineModule.dll','Unity.TextMeshPro.dll','UnityEngine.AudioModule.dll','UnityEngine.ParticleSystemModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.AIModule.dll','Unity.Netcode.Runtime.dll','Assembly-CSharp.dll') | ForEach-Object { '/reference:'+(Join-Path $managed $_) }
$references += '/reference:' + (Join-Path $managed 'DunGen.dll')
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$fixSources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'CEGA.RuntimeFixes') -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object FullName)
& $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ ('/out:'+(Join-Path $destination 'CEGARuntimeFixes.dll')) ('/reference:'+(Join-Path $core 'BepInEx.dll')) ('/reference:'+(Join-Path $core '0Harmony.dll')) ('/reference:'+(Join-Path $root 'BepInEx/plugins/IAmBatby-LethalLevelLoader/LethalLevelLoader.dll')) @references @fixSources
if ($LASTEXITCODE -ne 0) { throw 'Runtime fixes compilation failed.' }
& (Join-Path $PSScriptRoot 'Build-PluginIntegrity.ps1') -ReleaseRoot $root -RecordPlugin RuntimeFixes
