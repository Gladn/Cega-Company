param([string]$Artifacts,[string]$FixtureParent=$env:TEMP,[switch]$PowerShellOnly)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
if (!$Artifacts) { $Artifacts=Join-Path (Split-Path -Parent $repo) 'dist' }
. (Join-Path $repo 'Update.ps1')
function Assert-True($Value,[string]$Message) { if(!$Value){throw $Message} }
$fixture=Join-Path $FixtureParent ('cega-layout-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$expanded=Join-Path $fixture 'Release with spaces'
$asset=if ($PowerShellOnly) { 'CegaCompany-PowerShell.zip' } else { 'CegaCompany.zip' }
$zip=Join-Path $Artifacts $asset
Test-CegaArchiveHash $zip ($zip+'.sha256') ''
Expand-CegaRelease $zip $expanded
Test-CegaReleaseFiles $expanded (Get-CegaVersion $repo).version 'Gladn/Cega-Company' | Out-Null
$names=@((Get-ChildItem -LiteralPath $expanded -Force).Name | Sort-Object)
Assert-True (($names -join '|') -eq 'app|Lethal_Company_Mods.md|README.md|START.cmd') ('Unexpected physical root: '+($names -join ', '))
foreach($name in @('Common.ps1','CegaCompany.ps1','version.json','release-manifest.json','Build.ps1')) {
    Assert-True (Test-Path -LiteralPath (Join-Path $expanded ('app/'+$name))) "Missing app file: $name"
}
$guides=@('MODS.md','CHANGELOG.md','CONFIGURATION.md','COMPATIBILITY.md','KNOWN-ISSUES.md','TESTING.md','LOCALIZATION.md','LICENSE','THIRD_PARTY_NOTICES.md')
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
if ($PowerShellOnly) {
    Assert-True (!(Test-Path -LiteralPath (Join-Path $expanded 'app/installer'))) 'The PowerShell archive contains the C# launcher.'
    Assert-True (($info -join ' ') -match 'Installer Engine : PowerShell') 'The alternate launcher did not select PowerShell.'
    $previousMode=$env:CEGA_POWERSHELL_ONLY
    try {
        function Invoke-RestMethod {
            $prefix='https://github.com/Gladn/Cega-Company/releases/download/v9.99/'
            $assets=foreach($name in @('CegaCompany.zip','CegaCompany.zip.sha256','CegaCompany-PowerShell.zip','CegaCompany-PowerShell.zip.sha256')) {
                [pscustomobject]@{name=$name;browser_download_url=$prefix+$name}
            }
            [pscustomobject]@{tag_name='v9.99';assets=$assets}
        }
        $env:CEGA_POWERSHELL_ONLY='1'
        $config=Get-CegaVersion $repo
        $edition=Get-CegaLatestRelease $config
        Assert-True ($edition.ZipUrl.EndsWith('/CegaCompany-PowerShell.zip') -and $edition.HashUrl.EndsWith('/CegaCompany-PowerShell.zip.sha256')) 'Update selected the wrong archive or checksum.'
        $env:CEGA_POWERSHELL_ONLY=''
        Assert-True ((Get-CegaLatestRelease $config).ZipUrl.EndsWith('/CegaCompany.zip')) 'The standard launcher stopped selecting the main archive.'
    } finally { $env:CEGA_POWERSHELL_ONLY=$previousMode }
}
Write-Host 'PASS: physical four-entry root, app manifest and scripts, fresh START.cmd and information paths.'
