param([string]$Artifacts,[string]$FixtureParent=$env:TEMP,[string]$LegacyRoot)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
if (!$Artifacts) { $Artifacts=Join-Path (Split-Path -Parent $repo) 'dist' }
. (Join-Path $repo 'Update.ps1')
function Assert-True($Value,[string]$Message) { if(!$Value){throw $Message} }
$fixture=Join-Path $FixtureParent ('cega-layout-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$expanded=Join-Path $fixture 'Release with spaces'
Expand-CegaRelease (Join-Path $Artifacts 'CegaCompany.zip') $expanded
Test-CegaReleaseFiles $expanded (Get-CegaVersion $repo).version 'Gladn/Cega-Company' | Out-Null
$names=@((Get-ChildItem -LiteralPath $expanded -Force).Name | Sort-Object)
Assert-True (($names -join '|') -eq 'app|Lethal_Company_Mods.md|README.md|START.cmd') ('Unexpected physical root: '+($names -join ', '))
foreach($name in @('Common.ps1','CegaCompany.ps1','version.json','release-manifest.json','Build.ps1')) {
    Assert-True (Test-Path -LiteralPath (Join-Path $expanded ('app/'+$name))) "Missing app file: $name"
}
$guides=@('MODS.md','CHANGELOG.md','CONFIGURATION.md','COMPATIBILITY.md','KNOWN-ISSUES.md','TESTING.md','LOCALIZATION.md')
foreach($name in $guides) {
    Assert-True (Test-Path -LiteralPath (Join-Path $expanded ('app/'+$name)) -PathType Leaf) "Missing documentation in the main archive: $name"
}
Assert-True (!(Test-Path -LiteralPath (Join-Path $expanded 'app/.source-layout'))) 'Source-only marker shipped.'
$startup=& $env:ComSpec /d /c ('"'+(Join-Path $expanded 'START.cmd')+'" -Action Check -SkipStartupCheck') 2>&1
Assert-True ($LASTEXITCODE -eq 0) ('START.cmd failed: '+($startup -join ' '))
$game=Join-Path $fixture 'game'
New-Item -ItemType Directory -Path (Join-Path $game 'Lethal Company_Data') | Out-Null
Set-Content -LiteralPath (Join-Path $game 'Lethal Company.exe') 'fixture only'
$info=@('1','0') | & $env:ComSpec /d /c ('"'+(Join-Path $expanded 'START.cmd')+'" -SkipStartupCheck -GamePath "'+$game+'"') 2>&1
Assert-True ($LASTEXITCODE -eq 0 -and ($info -join ' ').Contains((Join-Path $expanded 'Lethal_Company_Mods.md'))) 'Information points to the wrong document folder.'
$legacy=Join-Path $fixture 'legacy'
Expand-CegaRelease (Join-Path $Artifacts 'CegaCompany-Lite.zip') $legacy
Test-CegaReleaseFiles $legacy (Get-CegaVersion $repo).version 'Gladn/Cega-Company' | Out-Null
foreach($name in $guides) {
    Assert-True (Test-Path -LiteralPath (Join-Path $legacy $name) -PathType Leaf) "Missing documentation in the Lite archive: $name"
}
if ($LegacyRoot) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -Command ('. '''+(Join-Path $LegacyRoot 'Update.ps1')+'''; Test-CegaReleaseFiles '''+$legacy+''' '''+(Get-CegaVersion $repo).version+''' ''Gladn/Cega-Company'' | Out-Null')
    Assert-True ($LASTEXITCODE -eq 0) 'Legacy updater rejected its compatibility package.'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $legacy 'CegaCompany.ps1') -Action Check -SkipStartupCheck
    Assert-True ($LASTEXITCODE -eq 0) 'Legacy compatibility entry failed.'
}
Write-Host 'PASS: physical four-entry root, app manifest and scripts, fresh START.cmd, information paths and legacy compatibility package.'
