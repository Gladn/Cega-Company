param([string]$Artifacts,[string]$FixtureParent=$env:TEMP)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
if (!$Artifacts) { $Artifacts=Join-Path (Split-Path -Parent $repo) 'dist' }
. (Join-Path $repo 'Update.ps1')
function Assert-True($Value,[string]$Message) { if(!$Value){throw $Message} }
$fixture=Join-Path $FixtureParent ('cega-layout-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$expanded=Join-Path $fixture 'Release with spaces'
$asset='CegaCompany.zip'
$zip=Join-Path $Artifacts $asset
Test-CegaArchiveHash $zip ($zip+'.sha256') ''
Expand-CegaRelease $zip $expanded
Test-CegaReleaseFiles $expanded (Get-CegaVersion $repo).version 'Gladn/Cega-Company' | Out-Null
$names=@((Get-ChildItem -LiteralPath $expanded -Force).Name | Sort-Object)
Assert-True (($names -join '|') -eq 'app|Lethal_Company_Mods.md|README.md|START.cmd') ('Unexpected physical root: '+($names -join ', '))
foreach($name in @('Common.ps1','CegaCompany.ps1','version.json','release-manifest.json','Build.ps1')) {
    Assert-True (Test-Path -LiteralPath (Join-Path $expanded ('app/'+$name))) "Missing app file: $name"
}
$guides=@('MODS.md','CHANGELOG.md','CONFIGURATION.md','COMPATIBILITY.md','KNOWN-ISSUES.md','RUNTIME-VERIFICATION.md','TESTING.md','LOCALIZATION.md','LICENSE','THIRD_PARTY_NOTICES.md')
foreach($name in $guides) {
    Assert-True (Test-Path -LiteralPath (Join-Path $expanded ('app/'+$name)) -PathType Leaf) "Missing documentation in the main archive: $name"
}
Assert-True (!(Test-Path -LiteralPath (Join-Path $expanded 'app/.source-layout'))) 'Source-only marker shipped.'
Assert-True (@(Get-ChildItem -LiteralPath $expanded -Recurse -File -Force | Where-Object { $_.Name -like 'Test-*.ps1' -or $_.Name -like 'RUN-*-TEST.cmd' }).Count -eq 0) 'Test launcher shipped.'
$startup=& $env:ComSpec /d /c ('"'+(Join-Path $expanded 'START.cmd')+'" -Action Check -SkipStartupCheck') 2>&1
Assert-True ($LASTEXITCODE -eq 0) ('START.cmd failed: '+($startup -join ' '))
$game=Join-Path $fixture 'game'
New-Item -ItemType Directory -Path (Join-Path $game 'Lethal Company_Data') | Out-Null
Set-Content -LiteralPath (Join-Path $game 'Lethal Company.exe') 'fixture only'
$info=@('1','0') | & $env:ComSpec /d /c ('"'+(Join-Path $expanded 'START.cmd')+'" -SkipStartupCheck -GamePath "'+$game+'"') 2>&1
Assert-True ($LASTEXITCODE -eq 0 -and ($info -join ' ').Contains((Join-Path $expanded 'Lethal_Company_Mods.md'))) 'Information points to the wrong document folder.'
Write-Host 'PASS: physical four-entry root, app manifest and scripts, fresh START.cmd and information paths.'
