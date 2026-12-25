param([string]$GamePath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game = Find-LethalCompany $GamePath
$managed = Join-Path $game 'Lethal Company_Data/Managed'
$core = Join-Path $root 'BepInEx/core'
$source = Join-Path $PSScriptRoot 'CEGA.Shlyopok'
$destination = Join-Path $root 'extras/BepInEx/plugins/CEGAShlyopok'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$references = @('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll',
    'UnityEngine.CoreModule.dll','UnityEngine.ImageConversionModule.dll','UnityEngine.AnimationModule.dll',
    'UnityEngine.AudioModule.dll','Unity.Netcode.Runtime.dll','Assembly-CSharp.dll') |
    ForEach-Object { '/reference:' + (Join-Path $managed $_) }
$resources = @(
    '/resource:' + (Join-Path $source 'mesh.bin') + ',CEGA.Shlyopok.mesh'
    '/resource:' + (Join-Path $source 'coat-atlas.png') + ',CEGA.Shlyopok.atlas'
    '/resource:' + (Join-Path $source 'music.wav') + ',CEGA.Shlyopok.music'
)
& $compiler @resources /nologo /codepage:65001 /noconfig /nostdlib+ /target:library /optimize+ `
    ('/out:' + (Join-Path $destination 'CEGAShlyopok.dll')) `
    ('/reference:' + (Join-Path $core 'BepInEx.dll')) ('/reference:' + (Join-Path $core '0Harmony.dll')) `
    @references (Join-Path $source 'ShlyopokAssets.cs') (Join-Path $source 'ShlyopokVisual.cs') `
    (Join-Path $source 'ShlyopokMusic.cs') (Join-Path $source 'ShlyopokPlugin.cs')
if ($LASTEXITCODE -ne 0) { throw 'Shlyopok compilation failed.' }
$musicHash=(Get-FileHash -LiteralPath (Join-Path $source 'music.wav') -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $source 'music.sha256'),$musicHash+"`n",[Text.UTF8Encoding]::new($false))
& (Join-Path $PSScriptRoot 'Build-PluginIntegrity.ps1') -ReleaseRoot $root -RecordPlugin Shlyopok
