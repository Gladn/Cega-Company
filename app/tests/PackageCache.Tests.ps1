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
