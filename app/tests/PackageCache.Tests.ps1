param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot),[string]$FixtureParent=$env:TEMP)
$ErrorActionPreference='Stop'
. (Join-Path $ReleaseRoot 'Common.ps1')
. (Join-Path $ReleaseRoot 'source/PackageCache.ps1')
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$fixture=Join-Path (Resolve-Path -LiteralPath $FixtureParent).Path ('cega-cache-'+[guid]::NewGuid().ToString('N'))
$cache=Join-Path $fixture 'package-cache'
New-Item -ItemType Directory -Path $cache -Force | Out-Null
$ids=@('Example-Mod-1.0.0','Example-Extra-1.0.0')
if ((Get-CegaPackageCacheKey $ids) -ne (Get-CegaPackageCacheKey @($ids[1],$ids[0]))) { throw 'Order changes the package cache key.' }

function Write-TestArchive([string]$File,[string[]]$Entries) {
    $archive=[IO.Compression.ZipFile]::Open($File,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in $Entries) {
            $entry=$archive.CreateEntry($name)
            $writer=[IO.StreamWriter]::new($entry.Open())
            try { $writer.Write('fixture package') } finally { $writer.Dispose() }
        }
    } finally { $archive.Dispose() }
}

$good=Join-Path $fixture 'good.zip'
$bad=Join-Path $fixture 'bad.zip'
$entries=@($ids | ForEach-Object {"package-cache/$_.zip"})
Write-TestArchive $bad ($entries+@('package-cache/../outside.zip'))
$refused=$false
try { Expand-CegaPackageCache $bad $cache $ids } catch { $refused=$true }
if (!$refused -or @(Get-ChildItem -LiteralPath $cache).Count) { throw 'An unexpected package caused writes to the cache.' }
Write-TestArchive $good $entries
Set-Content -LiteralPath (Join-Path $cache ($ids[0]+'.zip')) 'old package'
Expand-CegaPackageCache $good $cache $ids
foreach ($id in $ids) {
    if ((Get-Content -LiteralPath (Join-Path $cache ($id+'.zip')) -Raw) -ne 'fixture package') { throw 'A verified package was not installed in the cache.' }
}
function Invoke-WebRequest { throw 'Unexpected network access with a complete cache.' }
Import-CegaPackageCache $cache $ids
Write-Host 'PASS: stable package key, invalid archive refusal, atomic replacement, complete-cache reuse.'

$release=Join-Path $fixture 'release'
New-Item -ItemType Directory -Path $release | Out-Null
Copy-Item -LiteralPath (Join-Path $ReleaseRoot 'version.json') -Destination $release
Set-Content -LiteralPath (Join-Path $release 'MODS-LOCK.txt') -Value @((' '+$ids[0]+' '),$ids[1],'','Y4NGZ313-Y4NGZContent-1.1.1')
$key=Get-CegaPackageCacheKey $ids
$script:uri=$null
$script:answer=@{state='current';lockHash=$key}
function Invoke-RestMethod {
    param([string]$Uri)
    $script:uri=$Uri
    if ($null -eq $script:answer) { throw 'Fixture unavailable' }
    return $script:answer
}
$ready=Show-CegaPackageCacheStatus $release 6>&1 | Out-String
if ($script:uri -cne "https://cega-company.glladn.xyz/api/v1/package-cache/$key/status") { throw 'Console did not use the installation package key.' }
$script:answer=@{state='missing';lockHash=$key}
$missing=Show-CegaPackageCacheStatus $release 6>&1 | Out-String
$script:answer=@{state='mismatch';lockHash=$key}
$mismatch=Show-CegaPackageCacheStatus $release 6>&1 | Out-String
$script:answer=$null
$unavailable=Show-CegaPackageCacheStatus $release 6>&1 | Out-String
if ($missing -ne $mismatch -or @($ready,$missing,$unavailable | Select-Object -Unique).Count -ne 3 -or
    @($ready,$missing,$mismatch,$unavailable | Where-Object { !$_.Trim() -or $_.Contains($key) }).Count) {
    throw 'Console did not distinguish current, outdated and unreachable without displaying the cache identifier.'
}
$script:answer=@{state='current';version='9.99'}
$latest=Show-CegaPackageCacheStatus 6>&1 | Out-String
if ($script:uri -cne 'https://cega-company.glladn.xyz/api/v1/package-cache/latest/status' -or !$latest.Contains('9.99')) {
    throw 'Console status did not show the latest release independent of the local installer version.'
}
Write-Host 'PASS: cache status distinguishes all three results without printing package keys.'

$partial = Join-Path $fixture 'retry.zip.download'
$testPassword = 'a' * 64
$script:attempts = 0
$script:exitCodes = @(28, 18, 0)
$testUrl = 'https://example.invalid/package-cache.zip'
function Invoke-FixtureCurl {
    $configuration = @($input)
    if ($configuration.Count -ne 1 -or $configuration[0] -ne ('header = "Authorization: Bearer ' + $testPassword + '"')) { throw 'Authentication was not supplied through stdin.' }
    if ($args -notcontains '--continue-at' -or $args -notcontains '-' -or $args -notcontains $partial) { throw 'Retry did not reuse the partial file.' }
    $length = if ([IO.File]::Exists($partial)) { (Get-Item -LiteralPath $partial).Length } else { 0 }
    if ($length -ne $script:attempts) { throw 'A timed-out download lost the bytes already saved.' }
    $code = $script:exitCodes[$script:attempts++]
    if ($code -ne 22) { [IO.File]::AppendAllText($partial, '.') }
    $global:LASTEXITCODE = $code
}
function Start-Sleep { param([int]$Seconds) }
Receive-CegaPackageArchive 'Invoke-FixtureCurl' $testUrl $testPassword $partial
if ($script:attempts -ne 3 -or (Get-Item -LiteralPath $partial).Length -ne 3) { throw 'Download did not retry and resume after transient failures.' }

[IO.File]::Delete($partial)
$script:attempts = 0
$script:exitCodes = @(28, 28, 28, 28)
$failure = $null
try { Receive-CegaPackageArchive 'Invoke-FixtureCurl' $testUrl $testPassword $partial } catch { $failure = $_ }
if ($null -eq $failure -or $failure.Exception.Message -notmatch 'curl 28' -or $script:attempts -ne 4 -or (Get-Item -LiteralPath $partial).Length -ne 4) {
    throw 'Repeated timeouts did not stop after the retry budget and preserve the partial download.'
}

[IO.File]::Delete($partial)
$script:attempts = 0
$script:exitCodes = @(22)
$failure = $null
try { Receive-CegaPackageArchive 'Invoke-FixtureCurl' $testUrl $testPassword $partial } catch { $failure = $_ }
if ($null -eq $failure -or $failure.Exception.Message -notmatch 'curl 22' -or $script:attempts -ne 1) {
    throw 'A non-transient HTTP failure was retried.'
}
Write-Host 'PASS: transient errors resume, retries are bounded, and HTTP failures stop.'
