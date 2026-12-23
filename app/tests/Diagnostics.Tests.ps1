param([string]$ReleaseRoot = (Split-Path -Parent $PSScriptRoot), [string]$FixtureParent = $env:TEMP)
$ErrorActionPreference = 'Stop'
$ReleaseRoot = (Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$fixture = Join-Path (Resolve-Path -LiteralPath $FixtureParent).ProviderPath ('cega-diagnostics-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $fixture 'Diagnostics.exe'
& $compiler /nologo /target:exe ('/out:' + $exe) (Join-Path $ReleaseRoot 'source/CEGADiagnosticPreferences.cs') (Join-Path $ReleaseRoot 'source/CEGAFrameTime.cs') (Join-Path $ReleaseRoot 'source/CEGADiagnosticContract.cs') (Join-Path $ReleaseRoot 'source/CEGADiagnosticsText.cs') (Join-Path $ReleaseRoot 'source/CEGASessionFilePublisher.cs') (Join-Path $ReleaseRoot 'source/CEGADiagnosticsQueue.cs') (Join-Path $ReleaseRoot 'source/CEGAVoicePolicy.cs') (Join-Path $ReleaseRoot 'source/CEGA.Uncanny/HorrorScale.cs') (Join-Path $PSScriptRoot 'Diagnostics.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Diagnostics fixture compilation failed.' }
& $exe $fixture
if ($LASTEXITCODE -ne 0) { throw 'Diagnostics outbox test failed.' }
$cfg = Get-Content -LiteralPath (Join-Path $ReleaseRoot 'extras/BepInEx/config/cega.company.diagnostics.cfg') -Raw -Encoding UTF8
if ($cfg -notmatch '(?m)^Endpoint = https://cega-company\.glladn\.xyz\s*$') { throw 'Diagnostics config must use the public HTTPS name.' }
if ($cfg -match '(?im)^\s*UploadToken\s*=') { throw 'Ship no registration token in the public diagnostics configuration.' }
if ($cfg -match '\d{1,3}(\.\d{1,3}){3}') { throw 'Diagnostics config contains an address.' }
$readme = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $ReleaseRoot) 'README.md') -Raw -Encoding UTF8
if ($readme -notmatch 'Включить логирование' -or $readme -notmatch 'Выключить отправку') { throw 'Repository documentation must describe diagnostics consent.' }
$producer = Join-Path $fixture 'producer-batch.json'
if (-not (Test-Path -LiteralPath $producer)) { throw 'C# outbox did not write the producer batch.' }
$env:CEGA_CSHARP_BATCH = $producer
node --test (Join-Path (Split-Path -Parent $ReleaseRoot) 'diagnostics/test/remediation-roundtrip.test.js')
if ($LASTEXITCODE -ne 0) { throw 'C# producer batch did not survive the local API.' }
Write-Host 'PASS: diagnostic reports are sanitized, and the public config has no server address.'
