$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'source/CEGA.Shlyopok'
$binary = Join-Path $root 'extras/BepInEx/plugins/CEGAShlyopok/CEGAShlyopok.dll'

$reader = [IO.BinaryReader]::new([IO.File]::OpenRead((Join-Path $source 'mesh.bin')))
try {
    if ([Text.Encoding]::ASCII.GetString($reader.ReadBytes(4)) -ne 'SHLP' -or $reader.ReadInt32() -ne 1) { throw 'Invalid mesh header.' }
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

$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($binary))
foreach ($pair in @(@('CEGA.Shlyopok.mesh','mesh.bin'), @('CEGA.Shlyopok.atlas','coat-atlas.png'))) {
    $stream = $assembly.GetManifestResourceStream($pair[0])
    if ($null -eq $stream) { throw "Missing resource $($pair[0])." }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $actual = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $sha.Dispose(); $stream.Dispose() }
    if ($actual -ne (Get-FileHash -LiteralPath (Join-Path $source $pair[1]) -Algorithm SHA256).Hash) { throw "Stale resource $($pair[0])." }
}
if ($assembly.GetManifestResourceNames() -contains 'CEGA.Shlyopok.music') { throw 'Unexpected replacement music.' }

# Inspect metadata and user strings without requiring a local BepInEx installation.
$bytes = [IO.File]::ReadAllBytes($binary)
$metadata = [Text.Encoding]::ASCII.GetString($bytes)
$userStrings = [Text.Encoding]::Unicode.GetString($bytes) + [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)
foreach ($target in @('LethalThings.MonoBehaviours.Dingus','dingus','Start')) {
    if (!$userStrings.Contains($target)) { throw "Missing Maxwell integration target: $target" }
}
foreach ($forbidden in @('NeedyCats','ShlyopokMusic','AudioSource')) {
    if ($metadata.Contains($forbidden) -or $userStrings.Contains($forbidden)) {
        throw "Unexpected integration: $forbidden"
    }
}

$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $env:TEMP ('cega-shlyopok-' + [guid]::NewGuid().ToString('N') + '.exe')
try {
    & $compiler /nologo /target:exe (('/out:' + $exe)) (Join-Path $source 'ShlyopokSpace.cs') (Join-Path $PSScriptRoot 'ShlyopokSpace.Harness.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Space fixture compilation failed.' }
    & $exe (Join-Path $source 'mesh.bin')
    if ($LASTEXITCODE -ne 0) { throw 'Space fixture failed.' }
} finally {
    if (Test-Path -LiteralPath $exe -PathType Leaf) { Remove-Item -LiteralPath $exe -Force }
}
& (Join-Path $root 'source/Build-PluginIntegrity.ps1') -ReleaseRoot $root -Verify
Write-Host 'PASS: Maxwell target, embedded mesh and atlas, native audio boundary, and plugin records.'
