param([string]$ReleaseRoot = (Split-Path -Parent $PSScriptRoot), [string]$FixtureParent = $env:TEMP)
$ErrorActionPreference = 'Stop'
$ReleaseRoot = (Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$fixture = Join-Path (Resolve-Path -LiteralPath $FixtureParent).ProviderPath ('cega-diagnostics-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $fixture 'Diagnostics.exe'
& $compiler /nologo /target:exe ('/out:' + $exe) (Join-Path $ReleaseRoot 'source/CEGADiagnosticPreferences.cs') (Join-Path $ReleaseRoot 'source/CEGAFrameTime.cs') (Join-Path $ReleaseRoot 'source/CEGADiagnosticContract.cs') (Join-Path $ReleaseRoot 'source/CEGADiagnosticsQueue.cs') (Join-Path $PSScriptRoot 'Diagnostics.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Diagnostics fixture compilation failed.' }
& $exe $fixture
if ($LASTEXITCODE -ne 0) { throw 'Diagnostics outbox test failed.' }
$cfg = Get-Content -LiteralPath (Join-Path $ReleaseRoot 'extras/BepInEx/config/cega.company.diagnostics.cfg') -Raw -Encoding UTF8
if ($cfg -notmatch '(?m)^Endpoint = https://cega-company\.glladn\.xyz\s*$') { throw 'Diagnostics config must use the public HTTPS name.' }
if ($cfg -notmatch '(?m)^UploadToken = [0-9a-f]{64}\s*$') { throw 'Diagnostics config must contain the write token.' }
if ($cfg -match '\d{1,3}(\.\d{1,3}){3}') { throw 'Diagnostics config contains an address.' }
$readme = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $ReleaseRoot) 'README.md') -Raw -Encoding UTF8
if ($readme -notmatch 'согласие' -or $readme -notmatch 'Upload = false' -or $readme -notmatch 'cega-company\.glladn\.xyz') { throw 'Repository warning about diagnostics is missing.' }
Write-Host 'PASS: diagnostic reports are sanitized, and the public config has no server address.'
