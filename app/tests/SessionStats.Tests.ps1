param([string]$ReleaseRoot = (Split-Path -Parent $PSScriptRoot), [string]$FixtureParent = $env:TEMP, [string]$JsonAssembly)
$ErrorActionPreference = 'Stop'
$ReleaseRoot = (Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$fixture = Join-Path (Resolve-Path -LiteralPath $FixtureParent).ProviderPath ('cega-stats-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe = Join-Path $fixture 'SessionStats.exe'
if (!$JsonAssembly) {
    $JsonAssembly = Join-Path (Split-Path -Parent $ReleaseRoot) 'dist/stats-test-dependency/package/lib/net45/Newtonsoft.Json.dll'
}
if (!(Test-Path -LiteralPath $JsonAssembly -PathType Leaf)) { throw 'Supply the Newtonsoft.Json 13.0.3 net45 test assembly with -JsonAssembly.' }
Copy-Item -LiteralPath $JsonAssembly -Destination (Join-Path $fixture 'Newtonsoft.Json.dll')
& $compiler /nologo /target:exe ('/out:' + $exe) ('/reference:' + $JsonAssembly) ('/reference:' + (Join-Path (Split-Path $compiler) 'netstandard.dll')) (Join-Path $ReleaseRoot 'source/CEGASessionReportProjection.cs') (Join-Path $ReleaseRoot 'source/CEGADiagnosticPreferences.cs') (Join-Path $ReleaseRoot 'source/CEGASessionStatsArchive.cs') (Join-Path $PSScriptRoot 'SessionStats.Harness.cs')
if ($LASTEXITCODE -ne 0) { throw 'Session stats fixture compilation failed.' }
$output = & $exe $fixture
if ($LASTEXITCODE -ne 0) { throw 'Repeated stats publish was stored as another day.' }
$runDirectory = [string]@($output)[-1]
if (!(Test-Path -LiteralPath (Join-Path $runDirectory 'run.json'))) { throw 'Run summary was not written.' }
$run = Get-Content -LiteralPath (Join-Path $runDirectory 'run.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$day = Get-Content -LiteralPath (Join-Path $runDirectory 'day-seed-42.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$days = @(Get-ChildItem -LiteralPath $runDirectory -File -Filter 'day-*.json')
if ($run.schemaVersion -ne 1 -or $run.closedAtUtc -eq $null -or @($run.days).Count -ne 2) { throw 'Run summary is not a readable closed report.' }
if ($day.schemaVersion -ne 1 -or $day.dayId -ne 'seed-42' -or $day.report -notmatch 'beta') { throw 'Saved day report is not readable JSON.' }
if ($days.Count -ne 2) { throw 'Crash leftover or repeated publish changed the number of day reports.' }
if (Test-Path -LiteralPath (Join-Path $runDirectory 'day-seed-42.json.crash.tmp')) {
    $tmp = Get-Content -LiteralPath (Join-Path $runDirectory 'day-seed-42.json.crash.tmp') -Raw
    if ($tmp -notmatch 'truncated') { throw 'Crash leftover was overwritten.' }
}
Write-Host 'PASS: a repeated stats event stays one day report, and the saved JSON still parses.'
