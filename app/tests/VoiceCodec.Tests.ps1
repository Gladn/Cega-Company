$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
. (Join-Path $root 'AutoInstall.ps1')
$game = Find-LethalCompany
$managed = Join-Path $game 'Lethal Company_Data/Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $env:TEMP ('cega-voice-codec-' + [guid]::NewGuid().ToString('N') + '.exe')
$references = @('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.AudioModule.dll') | ForEach-Object { '/reference:' + (Join-Path $managed $_) }
& $compiler /nologo /noconfig /nostdlib+ /target:exe ('/out:' + $exe) @references (Join-Path $root 'source/CEGAVoiceWire.cs') (Join-Path $root 'source/CEGAVoiceLibrary.cs') (Join-Path $PSScriptRoot 'VoiceCodec.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Voice codec fixture failed to compile.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Voice codec fixture failed.' }
