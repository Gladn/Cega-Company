param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$root=Join-Path $env:TEMP ('cega-choice-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root | Out-Null
$env:LOCALAPPDATA=Join-Path $root 'local'
$game=Join-Path $root 'game'
$stage=Join-Path $root 'stage'
New-Item -ItemType Directory -Path (Join-Path $game 'BepInEx\config') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $stage 'config') -Force | Out-Null
$old=Join-Path $game 'BepInEx\config\cega.company.diagnostics.cfg'
$new=Join-Path $stage 'config\cega.company.diagnostics.cfg'
$pref=Join-Path $env:LOCALAPPDATA 'CEGA Company\Preferences.json'
Set-Content -LiteralPath $old -Value "Upload = false`r`nMode = ErrorsOnly`r`n" -Encoding ASCII
Set-Content -LiteralPath $new -Value "Upload = true`r`nMode = ErrorsOnly`r`n" -Encoding ASCII
New-Item -ItemType Directory -Path (Split-Path $pref) -Force | Out-Null
Set-Content -LiteralPath $pref -Value '{"upload":true}' -Encoding ASCII
. (Join-Path $ReleaseRoot 'AutoInstall.ps1')
Protect-CegaDiagnosticsChoice $game $stage
$stored=[IO.File]::ReadAllText($pref)
$staged=[IO.File]::ReadAllText($new)
if ($stored -notmatch '"upload"\s*:\s*false') { throw 'Config opt-out did not replace a previous upload:true preference.' }
if ($staged -notmatch '(?m)^Upload = false\s*$' -or $staged -match '(?m)^Upload = true\s*$') { throw 'Update config kept Upload = true after an opt-out.' }
Set-Content -LiteralPath $old -Value "Upload = true`r`nMode = ErrorsOnly`r`n" -Encoding ASCII
Set-Content -LiteralPath $new -Value "Upload = true`r`nMode = DiagnosticSession`r`n" -Encoding ASCII
Set-Content -LiteralPath $pref -Value '{ "upload" : false }' -Encoding ASCII
Protect-CegaDiagnosticsChoice $game $stage
$stored=[IO.File]::ReadAllText($pref)
$staged=[IO.File]::ReadAllText($new)
if ($stored -notmatch '"upload"\s*:\s*false') { throw 'Existing opt-out preference was rewritten.' }
if ($staged -notmatch '(?m)^Upload = false\s*$' -or $staged -notmatch '(?m)^Mode = Off\s*$') { throw 'Update did not keep a stored diagnostics opt-out.' }
Write-Host 'PASS: diagnostics opt-out survives a config replacement.'
