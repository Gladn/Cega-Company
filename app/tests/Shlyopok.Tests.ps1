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
foreach ($pair in @(@('CEGA.Shlyopok.mesh','mesh.bin'), @('CEGA.Shlyopok.atlas','coat-atlas.png'))) {
    $stream = $assembly.GetManifestResourceStream($pair[0])
    if ($null -eq $stream) { throw "Missing embedded resource $($pair[0])." }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $actual = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $sha.Dispose(); $stream.Dispose() }
    $expected = (Get-FileHash -LiteralPath (Join-Path $source $pair[1]) -Algorithm SHA256).Hash
    if ($actual -ne $expected) { throw "Stale resource $($pair[0])." }
}
& (Join-Path $root 'source/Build-PluginIntegrity.ps1') -ReleaseRoot $root -Verify
Write-Host 'PASS: Shlyopok V6 mesh, embedded atlas and plugin records.'
