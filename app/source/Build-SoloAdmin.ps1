param([string]$GamePath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game = Find-LethalCompany $GamePath
$managed = Join-Path $game 'Lethal Company_Data/Managed'
$core = Join-Path $root 'BepInEx/core'
$destination = Join-Path $root 'extras/BepInEx/plugins/CEGASoloAdmin'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$references = @('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll',
    'UnityEngine.CoreModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.AIModule.dll',
    'UnityEngine.IMGUIModule.dll','UnityEngine.TextRenderingModule.dll','Unity.InputSystem.dll',
    'Unity.Netcode.Runtime.dll','Assembly-CSharp.dll') |
    ForEach-Object { '/reference:' + (Join-Path $managed $_) }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'CEGA.SoloAdmin') -File -Filter '*.cs' |
    Sort-Object FullName | ForEach-Object FullName)
& $compiler /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ `
    ('/out:' + (Join-Path $destination 'CEGASoloAdmin.dll')) `
    ('/reference:' + (Join-Path $core 'BepInEx.dll')) ('/reference:' + (Join-Path $core '0Harmony.dll')) `
    @references @sources
if ($LASTEXITCODE -ne 0) { throw 'Solo Admin compilation failed.' }
& (Join-Path $PSScriptRoot 'Build-PluginIntegrity.ps1') -ReleaseRoot $root -RecordPlugin SoloAdmin
