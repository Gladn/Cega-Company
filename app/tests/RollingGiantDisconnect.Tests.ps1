param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$dir=Join-Path ([IO.Path]::GetTempPath()) ('cega-rolling-fixture-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
try {
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
    $exe=Join-Path $dir 'fixture.exe'
    & $compiler /nologo /target:exe ('/out:'+$exe) (Join-Path $PSScriptRoot 'RollingGiantDisconnect.Harness.cs') (Join-Path $ReleaseRoot 'source/CEGA.RuntimeFixes/Networking/RollingGiantDisconnectFix.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Fixture compilation failed.' }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'RollingGiant fixture failed.' }
} finally {
    if (Test-Path -LiteralPath $exe -PathType Leaf) { Remove-Item -LiteralPath $exe -Force }
    Remove-Item -LiteralPath $dir -Force
}
