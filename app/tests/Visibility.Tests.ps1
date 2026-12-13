param([string]$Artifacts,[string]$FixtureParent=$env:TEMP,[string]$LegacyRoot)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
if (!$Artifacts) {
    $artifactRoot=$repo
    if (Test-Path -LiteralPath (Join-Path $repo '.source-layout')) { $artifactRoot=Split-Path -Parent $repo }
    $Artifacts=Join-Path $artifactRoot 'dist'
}
. (Join-Path $repo 'Update.ps1')
function Assert-True($Value,[string]$Message) { if(!$Value){throw $Message} }
$fixture=Join-Path $FixtureParent ('cega-visibility-'+[guid]::NewGuid().ToString('N'))
$expanded=Join-Path $fixture 'Release with spaces'
New-Item -ItemType Directory -Path $fixture | Out-Null
$zip=Join-Path $Artifacts 'CegaCompany-Lite.zip'
Expand-CegaRelease $zip $expanded
Test-CegaReleaseFiles $expanded (Get-CegaVersion $repo).version 'Gladn/Cega-Company' | Out-Null
if ($LegacyRoot) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -Command ('. '''+(Join-Path $LegacyRoot 'Update.ps1')+'''; Test-CegaReleaseFiles '''+$expanded+''' '''+(Get-CegaVersion $repo).version+''' ''Gladn/Cega-Company'' | Out-Null')
    Assert-True ($LASTEXITCODE -eq 0) 'Legacy updater rejected the release.'
}
$visible=@((Get-ChildItem -LiteralPath $expanded).Name | Sort-Object)
Assert-True (($visible -join '|') -eq 'Lethal_Company_Mods.md|README.md|START.cmd') ('Unexpected visible files: '+($visible -join ', '))
Set-Content -LiteralPath (Join-Path $expanded 'my-notes.txt') 'personal file'
New-Item -ItemType Directory -Path (Join-Path $expanded 'package-cache'),(Join-Path $expanded '.cega'),(Join-Path $expanded 'BuildInfo-fixture') | Out-Null
$before=@{}
foreach($file in Get-ChildItem $expanded -Recurse -File -Force){$before[$file.FullName]=(Get-FileHash -LiteralPath $file.FullName).Hash}
Set-CegaReleaseVisibility $expanded
Set-CegaReleaseVisibility $expanded
foreach($path in $before.Keys){Assert-True ((Get-FileHash -LiteralPath $path).Hash -eq $before[$path]) 'Visibility changed file content.'}
Assert-True (Test-Path -LiteralPath (Join-Path $expanded 'my-notes.txt')) 'Personal file was hidden.'
Assert-True ((Get-ChildItem -LiteralPath $expanded).Name -contains 'my-notes.txt') 'Personal file visibility changed.'
foreach($name in @('package-cache','.cega','BuildInfo-fixture')) {
    Assert-True ((Get-Item -LiteralPath (Join-Path $expanded $name) -Force).Attributes -band [IO.FileAttributes]::Hidden) "Runtime folder remained visible: $name"
}
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try {
    foreach($name in @('Common.ps1','version.json','release-manifest.json','extras/','source/')) {
        Assert-True ($archive.GetEntry($name).ExternalAttributes -band [int][IO.FileAttributes]::Hidden) "ZIP visibility metadata missing: $name"
    }
} finally { $archive.Dispose() }
# Exercise START.cmd, without game operations or any startup network request.
$startup=& $env:ComSpec /d /c ('"'+(Join-Path $expanded 'START.cmd')+'" -Action Check -SkipStartupCheck') 2>&1
Assert-True ($LASTEXITCODE -eq 0) ('START.cmd failed: '+($startup -join ' '))
Write-Host 'PASS: three visible release files, hidden ZIP metadata, unchanged bytes, personal-file preservation, runtime folders and START.cmd.'
