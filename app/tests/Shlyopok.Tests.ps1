$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'source/CEGA.Shlyopok'
$binary = Join-Path $root 'extras/BepInEx/plugins/CEGAShlyopok/CEGAShlyopok.dll'

$reader = [IO.BinaryReader]::new([IO.File]::OpenRead((Join-Path $source 'mesh.bin')))
try {
    if ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(4)) -ne 'SHLP' -or $reader.ReadInt32() -ne 1) {
        throw 'Invalid mesh header.'
    }
    $vertices = $reader.ReadInt32(); $indices = $reader.ReadInt32(); $body = $reader.ReadInt32()
    if ($vertices -ne 9230 -or $indices -ne 53760 -or $body -ne 7865) { throw 'Unexpected V6 mesh dimensions.' }
    for ($i = 0; $i -lt $vertices; $i++) {
        for ($j = 0; $j -lt 8; $j++) {
            $v = $reader.ReadSingle()
            if ([float]::IsNaN($v) -or [float]::IsInfinity($v)) { throw 'Non-finite mesh value.' }
            if ($j -ge 6 -and ($v -lt 0 -or $v -gt 1)) { throw 'UV outside the atlas.' }
        }
    }
    for ($i = 0; $i -lt $indices; $i++) {
        $v = $reader.ReadInt32()
        if ($v -lt 0 -or $v -ge $vertices) { throw 'Triangle index outside the mesh.' }
    }
    if ($reader.BaseStream.Position -ne $reader.BaseStream.Length) { throw 'Trailing mesh data.' }
} finally { $reader.Dispose() }

# Read manifest resources without loading Unity or resolving the plugin's types.
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($binary))
foreach ($pair in @(@('CEGA.Shlyopok.mesh','mesh.bin'), @('CEGA.Shlyopok.atlas','coat-atlas.png'), @('CEGA.Shlyopok.music','music.wav'))) {
    $stream = $assembly.GetManifestResourceStream($pair[0])
    if ($null -eq $stream) { throw "Missing embedded resource $($pair[0])." }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $actual = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $sha.Dispose(); $stream.Dispose() }
    $expected = (Get-FileHash -LiteralPath (Join-Path $source $pair[1]) -Algorithm SHA256).Hash
    if ($actual -ne $expected) { throw "Stale resource $($pair[0])." }
}
$music = [IO.BinaryReader]::new([IO.File]::OpenRead((Join-Path $source 'music.wav')))
try {
    if ([Text.Encoding]::ASCII.GetString($music.ReadBytes(4)) -ne 'RIFF') { throw 'Invalid music container.' }
    $null = $music.ReadInt32()
    if ([Text.Encoding]::ASCII.GetString($music.ReadBytes(8)) -ne 'WAVEfmt ' -or $music.ReadInt32() -ne 16 -or
        $music.ReadUInt16() -ne 1 -or $music.ReadUInt16() -ne 1 -or $music.ReadInt32() -ne 24000 -or
        $music.ReadInt32() -ne 48000 -or $music.ReadUInt16() -ne 2 -or $music.ReadUInt16() -ne 16 -or
        [Text.Encoding]::ASCII.GetString($music.ReadBytes(4)) -ne 'data' -or $music.ReadInt32() -ne 384000) {
        throw 'Expected eight seconds of mono 24 kHz PCM16.'
    }
    $nonzero = $false
    while ($music.BaseStream.Position -lt $music.BaseStream.Length) { if ($music.ReadInt16() -ne 0) { $nonzero = $true; break } }
    if (!$nonzero) { throw 'Music is silent.' }
} finally { $music.Dispose() }
& (Join-Path $root 'source/Build-PluginIntegrity.ps1') -ReleaseRoot $root -Verify
Write-Host 'PASS: Shlyopok mesh, embedded atlas, music and plugin records.'
