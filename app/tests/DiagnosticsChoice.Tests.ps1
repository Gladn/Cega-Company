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

. (Join-Path $ReleaseRoot 'source/DiagnosticsConsent.ps1')
function Assert-GameClosed {}
function Read-Host { ConvertTo-SecureString ('b'*64) -AsPlainText -Force }
$script:admit=$false
$script:validRequest=$false
function Invoke-RestMethod {
    param([string]$Uri,[string]$Method,[hashtable]$Headers,[string]$Body)
    if ($Uri -notlike 'https://*/diagnostics/activate' -or $Method -ne 'Post' -or $Headers.Authorization -ne ('Bearer '+('b'*64))) {
        throw 'Incorrect credentials or destination'
    }
    if (!$script:admit) { throw 'Registration refused' }
    $request = $Body | ConvertFrom-Json
    $script:validRequest = $request.installId -cmatch '^install-[a-f0-9]{32}$' -and $request.peerId -cmatch '^peer-[a-f0-9]{32}$'
    return @{uploadToken=('a'*64)}
}
$token=Join-Path (Split-Path $pref) 'Diagnostics/OptIn/install-token'
$refused=$false
try { Set-CegaDiagnosticsUpload $true $game } catch { $refused=$true }
if (!$refused -or (Test-Path -LiteralPath $token) -or ([IO.File]::ReadAllText($pref) | ConvertFrom-Json).upload) {
    throw 'Failed server registration changed consent.'
}
$script:admit=$true
Set-CegaDiagnosticsUpload $true $game
if (!$script:validRequest -or [IO.File]::ReadAllText($token) -ne ('a'*64) -or !([IO.File]::ReadAllText($pref) | ConvertFrom-Json).upload) {
    throw 'Successful registration did not save the separate installation token and opt-in.'
}
$script:admit=$false
Set-CegaDiagnosticsUpload $false $game
if (([IO.File]::ReadAllText($pref) | ConvertFrom-Json).upload) { throw 'Turning off diagnostics failed.' }
Write-Host 'PASS: registration failure, token storage and password-free opt-out.'
