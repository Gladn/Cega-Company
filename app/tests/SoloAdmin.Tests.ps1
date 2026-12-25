$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $env:TEMP ('cega-solo-admin-' + [guid]::NewGuid().ToString('N') + '.exe')
try {
    & $compiler /nologo /target:exe ('/out:' + $exe) (Join-Path $root 'source/CEGA.SoloAdmin/SoloPolicy.cs') (Join-Path $PSScriptRoot 'SoloAdmin.Harness.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Solo Admin policy fixture did not compile.' }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'Solo Admin policy fixture failed.' }
} finally {
    if (Test-Path -LiteralPath $exe -PathType Leaf) { Remove-Item -LiteralPath $exe -Force }
}
