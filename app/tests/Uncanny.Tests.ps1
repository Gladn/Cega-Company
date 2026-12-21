$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$fixture = Join-Path $env:TEMP ('cega-uncanny-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$exe = Join-Path $fixture 'Uncanny.exe'
$source = Join-Path $root 'source/CEGA.Uncanny'
& $compiler /nologo /target:exe ('/out:' + $exe) (Join-Path $root 'source/CEGAAiLeaseBook.cs') (Join-Path $source 'HorrorScale.cs') (Join-Path $source 'BaitRules.cs') (Join-Path $source 'MimicMemory.cs') (Join-Path $source 'MemoryRoster.cs') (Join-Path $source 'UncannyStats.cs') (Join-Path $PSScriptRoot 'Uncanny.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Uncanny fixture compilation failed.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Uncanny fixture failed.' }
