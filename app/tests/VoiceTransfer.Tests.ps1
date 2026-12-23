$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $env:TEMP ('cega-voice-transfer-' + [guid]::NewGuid().ToString('N') + '.exe')
& $compiler /nologo /target:exe ('/out:' + $exe) (Join-Path $root 'source/CEGAVoiceTransfer.cs') (Join-Path $root 'source/CEGAVoiceLibrary.cs') (Join-Path $root 'source/CEGAVoiceLibrary.Packets.cs') (Join-Path $root 'source/CEGAVoiceLibrary.Storage.cs') (Join-Path $root 'source/CEGAVoiceWire.cs') (Join-Path $PSScriptRoot 'VoiceTransfer.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Voice transfer fixture failed to compile.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Voice transfer fixture failed.' }
$syncSource = Get-Content -LiteralPath (Join-Path $root 'source/CEGAVoiceSync.cs') -Raw
if ($syncSource -notmatch 'SendNamedMessage\(MessageName, clientId, writer, NetworkDelivery\.ReliableFragmentedSequenced\)') {
    throw 'Voice chunks no longer use the fragmenting NGO delivery channel.'
}
