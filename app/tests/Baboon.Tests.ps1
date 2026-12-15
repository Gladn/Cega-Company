$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$fixture = Join-Path $env:TEMP ('cega-baboon-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$exe = Join-Path $fixture 'Baboon.exe'
& $compiler /nologo /target:exe ('/out:' + $exe) (Join-Path $root 'source\CEGABaboonFear.cs') (Join-Path $PSScriptRoot 'Baboon.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Baboon fear fixture compilation failed.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Baboon fear fixture failed.' }
