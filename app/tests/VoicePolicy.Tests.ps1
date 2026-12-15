$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $env:TEMP ('cega-voice-policy-' + [guid]::NewGuid().ToString('N') + '.exe')
& $compiler /nologo /target:exe ('/out:' + $exe) (Join-Path $root 'source/CEGAVoicePolicy.cs') (Join-Path $PSScriptRoot 'VoicePolicy.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Voice policy fixture failed to compile.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Voice policy fixture failed.' }
