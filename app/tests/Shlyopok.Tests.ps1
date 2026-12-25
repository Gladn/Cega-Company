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

Add-Type -Path (Join-Path $root 'BepInEx/core/Mono.Cecil.dll')
$module = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($binary)
try {
    $strings = @()
    foreach ($type in $module.MainModule.Types) {
        foreach ($method in $type.Methods) {
            if (!$method.HasBody) { continue }
            foreach ($instruction in $method.Body.Instructions) {
                if ($instruction.OpCode.Name -eq 'ldstr') { $strings += [string]$instruction.Operand }
                if ($instruction.Operand -and $instruction.Operand.ToString() -match 'UnityEngine\.AudioSource::') {
                    throw 'Shlyopok must leave Maxwell audio to LethalThingsReloaded.'
                }
            }
        }
    }
    if ($strings -notcontains 'LethalThings.MonoBehaviours.Dingus' -or $strings -notcontains 'dingus' -or $strings -notcontains 'Start') {
        throw 'The Maxwell integration target is missing.'
    }
    if ($strings -match 'NeedyCats' -or $module.MainModule.Types.Name -contains 'ShlyopokMusic') {
        throw 'Unexpected NeedyCats or replacement music integration.'
    }
} finally { $module.Dispose() }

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
