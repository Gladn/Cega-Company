$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $env:TEMP ('cega-voice-codec-' + [guid]::NewGuid().ToString('N') + '.exe')
& $compiler /nologo /target:exe ('/out:' + $exe) (Join-Path $root 'source/CEGAVoiceWire.cs') (Join-Path $PSScriptRoot 'VoiceCodec.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Voice codec fixture failed to compile.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Voice codec fixture failed.' }
Remove-Item -LiteralPath $exe -ErrorAction SilentlyContinue
