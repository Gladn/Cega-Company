param([string]$Artifacts, [string]$FixtureParent=$env:TEMP)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
. (Join-Path $repo 'Common.ps1')
. (Join-Path $repo 'AutoInstall.ps1')
. (Join-Path $repo 'Remove.ps1')
. (Join-Path $repo 'Update.ps1')
$currentVersion=(Get-CegaVersion $repo).version
$parsedVersion=[version]$currentVersion
$nextVersion=('{0}.{1:00}' -f $parsedVersion.Major,($parsedVersion.Minor+1))
function Assert-True($Condition,[string]$Message) { if (!$Condition) { throw $Message } }
function Assert-Fails([scriptblock]$Action,[string]$Message) { $failed=$false; try { & $Action | Out-Null } catch { $failed=$true }; Assert-True $failed $Message }
$fixture=Join-Path $FixtureParent ('cega-tests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$notesHome=Join-Path $fixture 'notes'
New-Item -ItemType Directory -Path $notesHome | Out-Null
Copy-Item -LiteralPath (Join-Path $repo 'version.json') -Destination (Join-Path $notesHome 'version.json')
[IO.File]::WriteAllText((Join-Path $notesHome 'CHANGELOG.md'), "## [9.99] — 2026-12-14`n`n- Чужой выпуск.`n", [Text.UTF8Encoding]::new($false))
Assert-Fails { Get-CegaReleaseNotes $notesHome } 'A changelog for another version was accepted.'
foreach ($invalid in @(
    "## [9.99] — 2026-12-14`n### Изменено`n- Другой выпуск.`n## [$currentVersion] — 2026-12-14`n### Изменено`n- Нужный выпуск.",
    "## [$currentVersion] — 2026-12-14`n- Нет заголовка.",
    "## [$currentVersion] — 2026-12-14`n### Добавлено`nНет списка."
)) {
    [IO.File]::WriteAllText((Join-Path $notesHome 'CHANGELOG.md'), $invalid)
    Assert-Fails { Get-CegaReleaseNotes $notesHome } 'An invalid top release section was accepted.'
}
$releaseNotes=Get-CegaReleaseNotes $repo
Assert-True ($releaseNotes.StartsWith("# Cega Company $currentVersion`n")) 'Release notes are not taken from CHANGELOG.md.'
Assert-True ($releaseNotes.Contains("`n- ")) 'Release notes have no player-facing changes.'
function Assert-GameClosed([string]$Target) { Assert-True ($Target.StartsWith($fixture+'\',[StringComparison]::OrdinalIgnoreCase)) 'Test attempted to touch the real game.' }
$game=Join-Path $fixture 'Game with spaces'
$built=Join-Path $fixture 'built/BepInEx'
$report=Join-Path $fixture 'report'
$saves=Join-Path $fixture 'saves'
New-Item -ItemType Directory -Path $game,(Join-Path $built 'core'),(Join-Path $built 'plugins'),$report,$saves | Out-Null
Set-Content (Join-Path $game 'Lethal Company.exe') 'fixture executable'
Set-Content (Join-Path $built 'core/BepInEx.Preloader.dll') 'fixture loader'
Set-Content (Join-Path $built 'plugins/test.dll') 'fixture plugin'
Set-Content (Join-Path $report 'MODS-LOCK.txt') 'fixture lock'
foreach ($name in @('winhttp.dll','doorstop_config.ini')) { Set-Content (Join-Path $report $name) "new $name"; Set-Content (Join-Path $game $name) "old $name" }
New-Item -ItemType Directory (Join-Path $game 'BepInEx') | Out-Null
Set-Content (Join-Path $game 'BepInEx/old.dll') 'old plugin'
Write-CegaJson (Join-Path $game 'CegaCompany-install.json') @{product='Cega Company';version='1.00'}
Set-Content (Join-Path $saves 'LCSaveFile1') 'precious fixture save'
$saveHash=(Get-FileHash (Join-Path $saves 'LCSaveFile1')).Hash
$originalBackup=${function:Backup-LethalSaves}
function Backup-LethalSaves([string]$Backup) { & $originalBackup $Backup $saves }
$backup=Install-LethalMods $game $built $report
Assert-True ((Get-CegaInstalledVersion $game) -eq $currentVersion) 'Installation receipt version missing.'
$installReceipt = Get-Content (Join-Path $game 'CegaCompany-install.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$lockHash = (Get-FileHash (Join-Path $report 'MODS-LOCK.txt')).Hash
Assert-True ($installReceipt.schemaVersion -eq 1 -and $installReceipt.installId -eq ($currentVersion + ':' + $lockHash)) 'Install receipt is missing its schema or install id.'
$crashReceipt = Join-Path $game 'CegaCompany-install.json.crash.tmp'
Set-Content -LiteralPath $crashReceipt -Value '{truncated'
Assert-True ((Get-CegaInstalledVersion $game) -eq $currentVersion) 'A crash leftover hid the saved install receipt.'
Remove-Item -LiteralPath $crashReceipt -Force
Assert-True (Test-Path (Join-Path $backup 'BepInEx/old.dll')) 'Old mods not backed up.'
Assert-True ((Get-FileHash (Join-Path $backup 'PlayerSaves/LCSaveFile1')).Hash -eq $saveHash) 'Save backup mismatch.'
Assert-True ((Get-Content (Join-Path $backup 'CegaCompany-install.json') -Raw | ConvertFrom-Json).version -eq '1.00') 'Old version receipt not backed up.'
Write-Host 'PASS: installation, old receipt backup, new receipt and save backup.'

$script:failMove=$null
$script:failInstallStage=$true
function Move-Item {
    param([string]$LiteralPath,[string]$Destination,[switch]$Force,[string]$ErrorAction)
    if ($script:failInstallStage -and $LiteralPath -like '*LethalCompany-Cega-stage-*\winhttp.dll') { $script:failInstallStage=$false; throw 'Injected install-stage failure' }
    if ($script:failMove -and $LiteralPath -eq $script:failMove) { $script:failMove=$null; throw 'Injected move failure' }
    Microsoft.PowerShell.Management\Move-Item @PSBoundParameters
}
Assert-Fails { Install-LethalMods $game $built $report } 'Partial installation failure was not detected.'
Assert-True (Test-Path (Join-Path $game 'BepInEx/plugins/test.dll')) 'Installation rollback lost plugins.'
Assert-True ((Get-CegaInstalledVersion $game) -eq $currentVersion) 'Installation rollback lost version receipt.'
Write-Host 'PASS: partial installation failure restores previous mods and receipt.'
$script:failMove=Join-Path $game 'doorstop_config.ini'
Assert-Fails { Remove-CegaMods $game } 'Uninstall failure was not detected.'
Assert-True (Test-Path (Join-Path $game 'BepInEx/plugins/test.dll')) 'Uninstall rollback lost plugins.'
Assert-True ((Get-CegaInstalledVersion $game) -eq $currentVersion) 'Uninstall rollback lost version receipt.'
$removed=Remove-CegaMods $game
foreach ($name in @('BepInEx','winhttp.dll','doorstop_config.ini','CegaCompany-install.json')) { Assert-True (!(Test-Path (Join-Path $game $name))) "Uninstall left $name active." }
Assert-True (Test-Path (Join-Path $removed 'BepInEx/plugins/test.dll')) 'Uninstall did not retain backup.'
Assert-True ((Get-FileHash (Join-Path $saves 'LCSaveFile1')).Hash -eq $saveHash) 'Uninstall changed saves.'
Assert-True ($null -eq (Remove-CegaMods $game)) 'Repeated uninstall should be harmless.'
Remove-Item Function:\Move-Item
Write-Host 'PASS: uninstall, rollback on partial failure, preserved saves and repeated uninstall.'
$retain=Join-Path $fixture 'retain'
New-Item -ItemType Directory -Path $retain | Out-Null
1..4 | ForEach-Object { $dir=Join-Path $retain ("copy-$_"); New-Item -ItemType Directory -Path $dir | Out-Null; Set-Content (Join-Path $dir 'marker.txt') $_; (Get-Item -LiteralPath $dir).LastWriteTime=(Get-Date).AddMinutes(-$_) }
Remove-CegaOldChildren $retain 'copy-*' 2
$left=@(Get-ChildItem -LiteralPath $retain -Directory | Sort-Object Name | ForEach-Object Name)
Assert-True (($left -join ',') -eq 'copy-1,copy-2') 'Retention did not keep the two newest copies.'
$linkParent=Join-Path $fixture 'link-parent'
$linkTarget=Join-Path $fixture 'link-target'
New-Item -ItemType Directory -Path $linkParent,$linkTarget | Out-Null
Set-Content (Join-Path $linkTarget 'keep.txt') 'safe'
cmd /c mklink /J "$linkParent\link-old" "$linkTarget" | Out-Null
New-Item -ItemType Directory -Path (Join-Path $linkParent 'link-new') | Out-Null
(Get-Item -LiteralPath (Join-Path $linkParent 'link-old')).LastWriteTime=(Get-Date).AddDays(-1)
Assert-Fails { Remove-CegaOldChildren $linkParent 'link-*' 1 } 'Prune agreed to delete a directory link.'
Assert-True (Test-Path -LiteralPath (Join-Path $linkTarget 'keep.txt')) 'Prune deleted the target of a directory link.'
Write-Host 'PASS: only two newest copies are kept, and directory links are refused.'

Assert-True ([version]'1.10' -gt [version]'1.09') 'Version comparison failed.'
Assert-Fails { Get-CegaChildPath $fixture '../escape' } 'Traversal path allowed.'
if (!$Artifacts) {
    $artifactRoot=$repo
    if (Test-Path -LiteralPath (Join-Path $repo '.source-layout')) { $artifactRoot=Split-Path -Parent $repo }
    $Artifacts=Join-Path $artifactRoot 'dist'
    & (Join-Path $repo 'source/New-Release.ps1') -OutputDirectory $Artifacts
}
$sourceZip=Join-Path $Artifacts 'CegaCompany.zip'
$nextSource=Join-Path $fixture 'next-source'
Expand-CegaRelease $sourceZip $nextSource
$version=Get-CegaVersion $nextSource
$version.version=$nextVersion
$nextPayload=Get-CegaPayloadRoot $nextSource
Write-CegaJson (Join-Path $nextPayload 'version.json') $version
$nextArtifacts=Join-Path $fixture 'next-artifacts'
& (Join-Path $nextPayload 'source/New-Release.ps1') -ReleaseRoot $nextSource -OutputDirectory $nextArtifacts -UpdatedDate '2026-12-15' -PrebuiltCliDirectory (Join-Path $nextPayload 'installer')
$archiveFiles=@((Get-ChildItem -LiteralPath $nextArtifacts -Force).Name | Sort-Object)
Assert-True (($archiveFiles -join '|') -eq 'CegaCompany.zip|CegaCompany.zip.sha256') 'Packaging generated extra release assets.'
$fakeZip=Join-Path $nextArtifacts 'CegaCompany.zip'
$fake=[pscustomobject]@{Version=$nextVersion;Tag=('v'+$nextVersion);ZipUrl='https://github.com/Gladn/Cega-Company/releases/download/v1.02/CegaCompany.zip';HashUrl='https://github.com/Gladn/Cega-Company/releases/download/v1.02/CegaCompany.zip.sha256';Digest='sha256:'+(Get-FileHash $fakeZip).Hash.ToLowerInvariant()}
$script:installCalls=0; $script:downloadCalls=0; $script:failInstall=$false; $script:corruptHash=$false
function Get-CegaLatestRelease($Config) { return $fake }
function Get-CegaDownload([string]$Url,[string]$Path) {
    $script:downloadCalls++
    if ($Url.EndsWith('.sha256')) {
        if ($script:corruptHash) { Set-Content -LiteralPath $Path -Value ('0'*64) }
        else { Copy-Item -LiteralPath ($fakeZip+'.sha256') -Destination $Path }
    } else { Copy-Item -LiteralPath $fakeZip -Destination $Path }
}
function Invoke-CegaReleaseInstall([string]$ReleaseRoot,[string]$Game,[string]$Cache) {
    Assert-GameClosed $Game
    $script:installCalls++
    if ($script:failInstall) { throw 'Injected build/install failure' }
    Write-CegaJson (Join-Path $Game 'CegaCompany-install.json') @{product='Cega Company';version=(Get-CegaVersion $ReleaseRoot).version}
}
$app=Join-Path $fixture 'app'
New-Item -ItemType Directory -Path $app | Out-Null
Set-Content -LiteralPath (Join-Path $app 'Lethal_Company_Mods.md') -Value 'Previous mod list'
Set-Content -LiteralPath (Join-Path $app 'README.md') -Value 'Previous README'
Set-Content -LiteralPath (Join-Path $app 'notes.txt') -Value 'Personal file'
$receiptPath=Join-Path $game 'CegaCompany-install.json'
Write-CegaJson $receiptPath @{product='Cega Company';version='1.00'}
$receiptHash=(Get-FileHash $receiptPath).Hash
$script:failInstall=$true
$next=Install-CegaUpdate $app $repo
Assert-True ($next -is [string]) 'Update leaked command output into the returned path.'
Assert-True ((Get-CegaVersion $next).version -eq $nextVersion) 'Updated files were not selected.'
Assert-True ((Get-CegaActiveRelease $app $repo) -eq $next) 'Active pointer not switched.'
Assert-True ($script:installCalls -eq 0 -and (Get-FileHash $receiptPath).Hash -eq $receiptHash) 'Update touched the game installation.'
foreach ($name in @('Lethal_Company_Mods.md','README.md')) {
    Assert-True ((Get-FileHash (Join-Path $app $name)).Hash -eq (Get-FileHash (Join-Path $next $name)).Hash) "Public $name was left stale."
}
Assert-True ((Get-Content (Join-Path $app 'notes.txt')) -eq 'Personal file') 'Update touched a personal file.'
$releaseParent = Join-Path $app '.cega/releases'
$releaseCount = @(Get-ChildItem -LiteralPath $releaseParent -Force -Directory).Count
Remove-Item -LiteralPath (Join-Path $app '.cega/active.json') -Force
$script:downloadCalls = 0
$calls = $script:installCalls
$reused = Install-CegaUpdate $app $repo
Assert-True ($reused -eq $next) 'Repeated update did not reuse the extracted release.'
Assert-True ($script:installCalls -eq $calls) 'Repeated update installed the same build again.'
Assert-True ($script:downloadCalls -eq 0) 'Repeated update downloaded the same build again.'
Assert-True (@(Get-ChildItem -LiteralPath $releaseParent -Force -Directory).Count -eq $releaseCount) 'Repeated update created a second release copy.'
Assert-True ((Get-CegaActiveRelease $app $repo) -eq $next) 'Repeated update did not restore the active pointer.'
$activeReceipt = Get-Content (Join-Path $app '.cega/active.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Assert-True ($activeReceipt.schemaVersion -eq 1 -and $activeReceipt.installId) 'Activation record is missing its schema or install id.'
Write-Host 'PASS: repeated update reuses the checked release and does not install it again.'
Set-Content -LiteralPath (Join-Path $app 'Lethal_Company_Mods.md') -Value 'Stale list with current installer'
Remove-Item -LiteralPath (Join-Path $app 'README.md')
$again=Install-CegaUpdate $app (Get-CegaPayloadRoot $next)
Assert-True ($null -eq $again -and $script:installCalls -eq 0) 'Up-to-date update reinstalled unexpectedly.'
foreach ($name in @('Lethal_Company_Mods.md','README.md')) {
    Assert-True ((Get-FileHash (Join-Path $app $name)).Hash -eq (Get-FileHash (Join-Path $next $name)).Hash) "Current installer did not restore $name."
}
Write-Host "PASS: verified update $currentVersion -> $nextVersion, activation, receipt and public document refresh without reinstall."
Set-Content -LiteralPath (Join-Path $app 'Lethal_Company_Mods.md') -Value 'Stale list after legacy updater'
$launch=& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repo 'CegaCompany.ps1') -Action Check -SkipStartupCheck -AppHome $app -GamePath $game
Assert-True ($LASTEXITCODE -eq 0 -and ($launch -join ' ').Contains("Cega Company: $nextVersion")) 'Console did not delegate to the active app payload.'
Assert-True ((Get-FileHash (Join-Path $app 'Lethal_Company_Mods.md')).Hash -eq (Get-FileHash (Join-Path $next 'Lethal_Company_Mods.md')).Hash) 'Startup did not refresh the list after legacy activation.'
Write-Host 'PASS: console delegates to the active payload and refreshes documents after legacy activation.'

$legacyHome=Join-Path $fixture 'legacy-clean-layout'
$legacyApp=Join-Path $legacyHome 'app'
New-Item -ItemType Directory -Path $legacyApp -Force | Out-Null
Copy-Item (Join-Path $repo 'version.json') -Destination $legacyApp
Copy-Item (Join-Path $next 'START.cmd') -Destination $legacyHome
Set-Content -LiteralPath (Join-Path $legacyHome 'Lethal_Company_Mods.md') -Value 'Stale list at the launcher root'
$legacyNext=Install-CegaUpdate $legacyApp $legacyApp
Assert-True ((Get-FileHash (Join-Path $legacyHome 'Lethal_Company_Mods.md')).Hash -eq (Get-FileHash (Join-Path $legacyNext 'Lethal_Company_Mods.md')).Hash) 'Legacy clean layout put the list under app instead of next to START.cmd.'
Assert-True (!(Test-Path (Join-Path $legacyApp 'Lethal_Company_Mods.md'))) 'Legacy clean layout created a second visible mod list.'
Write-Host 'PASS: legacy app/.cega updates documents next to the root launcher.'

$script:failInstall=$false; $script:corruptHash=$true
$corruptApp=Join-Path $fixture 'corrupt-app'
New-Item -ItemType Directory -Path $corruptApp | Out-Null
Set-Content -LiteralPath (Join-Path $corruptApp 'Lethal_Company_Mods.md') -Value 'Previous mod list'
$calls=$script:installCalls
Assert-Fails { Install-CegaUpdate $corruptApp $repo } 'Corrupt ZIP checksum accepted.'
Assert-True ($script:installCalls -eq $calls) 'Install ran after checksum failure.'
Assert-True (!(Test-Path (Join-Path $corruptApp '.cega/active.json'))) 'Bad ZIP changed the active release.'
Assert-True ((Get-Content (Join-Path $corruptApp 'Lethal_Company_Mods.md')) -eq 'Previous mod list') 'Bad ZIP changed the visible mod list.'
Write-Host 'PASS: checksum failure keeps old installer files.'

$tamper=Join-Path $fixture 'tamper'
Expand-CegaRelease $sourceZip $tamper
Add-Content (Join-Path $tamper 'README.md') 'tampered'
Assert-Fails { Test-CegaReleaseFiles $tamper $currentVersion 'Gladn/Cega-Company' } 'Modified file passed integrity verification.'
$badZip=Join-Path $fixture 'traversal.zip'
$stream=[IO.File]::Open($badZip,[IO.FileMode]::CreateNew)
$archive=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
$entry=$archive.CreateEntry('../escape.txt')
$writer=[IO.StreamWriter]::new($entry.Open()); $writer.Write('escape'); $writer.Dispose(); $archive.Dispose(); $stream.Dispose()
Assert-Fails { Expand-CegaRelease $badZip (Join-Path $fixture 'unsafe-extract') } 'ZIP traversal accepted.'
Assert-True (!(Test-Path (Join-Path $fixture 'escape.txt'))) 'ZIP escaped extraction root.'
Write-Host 'PASS: tampered release file and ZIP traversal rejected.'
$menu=Get-Content -LiteralPath (Join-Path $repo 'CegaCompany.ps1') -Raw
foreach ($line in @('1. Информация','2. Установить моды','3. Обновить сборку','4. Проверить целостность','5. Диагностика','6. Откатить обновление','7. Очистить кеш','8. Удалить моды','10. Выбрать версию','0. Выход')) {
    Assert-True ($menu.Contains($line)) "Menu is missing: $line"
}
Assert-True ($menu.Contains('function Read-CegaMenuChoice')) 'The choice prompt is not isolated from menu items.'
$releaseConfig=Get-CegaVersion $repo
$sampleZip='https://github.com/Gladn/Cega-Company/releases/download/v1.10/CegaCompany.zip'
$sampleHash='https://github.com/Gladn/Cega-Company/releases/download/v1.10/CegaCompany.zip.sha256'
$sample=[pscustomobject]@{draft=$false;prerelease=$false;tag_name='v1.10';html_url='https://github.com/Gladn/Cega-Company/releases/tag/v1.10';assets=@(
    [pscustomobject]@{name='CegaCompany.zip';browser_download_url=$sampleZip;digest='sha256:abc'},
    [pscustomobject]@{name='CegaCompany.zip.sha256';browser_download_url=$sampleHash;digest=$null}
)}
$parsedRelease=Convert-CegaGitHubRelease $releaseConfig $sample
Assert-True ($parsedRelease.Version -eq '1.10' -and $parsedRelease.ZipUrl -eq $sampleZip) 'A published release was not accepted.'
Assert-True ($null -eq (Convert-CegaGitHubRelease $releaseConfig ([pscustomobject]@{draft=$true;prerelease=$false;tag_name='v1.10';assets=@()}))) 'A draft release was offered.'
Assert-True ($null -eq (Convert-CegaGitHubRelease $releaseConfig ([pscustomobject]@{draft=$false;prerelease=$true;tag_name='v1.10';assets=$sample.assets}))) 'A prerelease was offered.'
Assert-True ($null -eq (Convert-CegaGitHubRelease $releaseConfig ([pscustomobject]@{draft=$false;prerelease=$false;tag_name='v1.1';assets=$sample.assets}))) 'A short version tag was offered.'
function New-FixtureRelease([string]$Path,[string]$Version,[string]$Body) {
    New-Item -ItemType Directory -Path $Path -Force | Out-Null
    Write-CegaJson (Join-Path $Path 'version.json') ([ordered]@{product='Cega Company';version=$Version;repository='Gladn/Cega-Company';assetName='CegaCompany.zip';schemaVersion=1})
    [IO.File]::WriteAllText((Join-Path $Path 'marker.txt'),$Body,[Text.UTF8Encoding]::new($false))
    $files=@('version.json','marker.txt') | ForEach-Object { [ordered]@{path=$_;sha256=(Get-FileHash -LiteralPath (Join-Path $Path $_) -Algorithm SHA256).Hash.ToLowerInvariant()} }
    Write-CegaJson (Join-Path $Path 'release-manifest.json') ([ordered]@{product='Cega Company';schemaVersion=1;version=$Version;files=$files})
}
$releaseHome=Join-Path $fixture 'rollback-home'
New-FixtureRelease $releaseHome '1.28' 'original'
$previous=Join-Path $releaseHome '.cega/releases/1.29-aaaa1111'
$current=Join-Path $releaseHome '.cega/releases/1.31-bbbb2222'
New-FixtureRelease $previous '1.29' 'previous'
New-FixtureRelease $current '1.31' 'current'
$listed=Test-CegaListedFiles $current
Assert-True $listed.Ok 'Clean release failed its manifest check.'
[IO.File]::WriteAllText((Join-Path $current 'marker.txt'),'changed',[Text.UTF8Encoding]::new($false))
$broken=Test-CegaListedFiles $current
Assert-True ((!$broken.Ok) -and (($broken.Problems -join ' ') -like '*marker.txt*')) 'Changed release file was accepted.'
New-FixtureRelease $current '1.31' 'current'
$rollbackGame=Join-Path $fixture 'rollback-game'
New-Item -ItemType Directory -Path $rollbackGame,(Join-Path $rollbackGame 'Cache'),(Join-Path $rollbackGame 'BepInEx\cache') -Force | Out-Null
Set-Content (Join-Path $rollbackGame 'Lethal Company.exe') 'game'
Set-Content (Join-Path $rollbackGame 'Cache\bundle.bin') 'bundle'
Set-Content (Join-Path $rollbackGame 'BepInEx\cache\asset.bin') 'asset'
$lockBody='package-a'
Set-Content (Join-Path $rollbackGame 'MODS-LOCK.txt') $lockBody
$lockHash=(Get-FileHash (Join-Path $rollbackGame 'MODS-LOCK.txt')).Hash
Write-CegaJson (Join-Path $rollbackGame 'CegaCompany-install.json') ([ordered]@{product='Cega Company';version='1.31';modLockSha256=$lockHash})
foreach ($name in @('winhttp.dll','doorstop_config.ini')) { Set-Content (Join-Path $rollbackGame $name) $name }
New-Item -ItemType Directory (Join-Path $rollbackGame 'BepInEx\core') -Force | Out-Null
Set-Content (Join-Path $rollbackGame 'BepInEx\core\BepInEx.Preloader.dll') 'loader'
Assert-True (Test-CegaGameFiles $rollbackGame).Ok 'Complete game install failed integrity.'
Set-Content (Join-Path $rollbackGame 'MODS-LOCK.txt') 'tampered'
Assert-True (!(Test-CegaGameFiles $rollbackGame).Ok) 'Tampered mod list passed the game check.'
$candidate=Get-CegaRollbackRelease $releaseHome $current
Assert-True ($candidate.VersionText -eq '1.29' -and $candidate.Relative -eq '.cega/releases/1.29-aaaa1111') 'Rollback did not select the nearest older release.'
$script:failInstall=$true
Assert-Fails { Restore-CegaRelease $releaseHome $current $rollbackGame $candidate } 'Failed rollback was not reported.'
Assert-True (!(Test-Path (Join-Path $releaseHome '.cega/active.json'))) 'Failed rollback switched the active release.'
$script:failInstall=$false
$restored=Restore-CegaRelease $releaseHome $current $rollbackGame $candidate
Assert-True ($restored -eq $previous) 'Rollback did not return the previous release.'
$active=Get-Content (Join-Path $releaseHome '.cega/active.json') -Raw | ConvertFrom-Json
Assert-True ($active.version -eq '1.29' -and $active.relativePath -eq '.cega/releases/1.29-aaaa1111') 'Active pointer was not moved to the previous release.'
Assert-True ((Get-CegaInstalledVersion $rollbackGame) -eq '1.29') 'Rollback did not reinstall the previous mods.'
New-Item -ItemType Directory (Join-Path $releaseHome 'package-cache') -Force | Out-Null
Set-Content (Join-Path $releaseHome 'package-cache\package.zip') 'downloaded'
New-Item -ItemType Directory (Join-Path $releaseHome '.cega/download-abc123') -Force | Out-Null
Set-Content (Join-Path $releaseHome '.cega/download-abc123\CegaCompany.zip') 'partial'
$cleared=@(Clear-CegaCache $releaseHome $rollbackGame)
Assert-True (!(Test-Path (Join-Path $releaseHome 'package-cache\package.zip'))) 'Package cache was not cleared.'
Assert-True (!(Test-Path (Join-Path $releaseHome '.cega/download-abc123'))) 'Partial download was not cleared.'
Assert-True (!(Test-Path (Join-Path $rollbackGame 'Cache\bundle.bin')) -and !(Test-Path (Join-Path $rollbackGame 'BepInEx\cache\asset.bin'))) 'Game bundle cache was not cleared.'
Assert-True ((Test-Path (Join-Path $previous 'marker.txt')) -and (Test-Path (Join-Path $releaseHome '.cega/active.json'))) 'Cache cleanup removed a release or its pointer.'
Assert-True ($cleared.Count -ge 3) 'Cache cleanup did not report the removed locations.'
$previousProfile=$env:USERPROFILE
try {
    $env:USERPROFILE=Join-Path $fixture 'diagnostics-profile'
    $playerLogs=Join-Path $env:USERPROFILE 'AppData/LocalLow/ZeekerssRBLX/Lethal Company'
    New-Item -ItemType Directory -Path $playerLogs -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $playerLogs 'Player.log') 'fixture player log'
    $report=Write-CegaDiagnostics $releaseHome $current $rollbackGame '1.31'
} finally { $env:USERPROFILE=$previousProfile }
Assert-True ((Test-Path $report) -and ((Get-Content $report -Raw) -match 'Installer: 1.31')) 'Diagnostics report was not written.'
Write-Host 'PASS: integrity, nearest rollback, failed rollback, cache cleanup and diagnostics.'
Write-Host "ALL TESTS PASSED. Fixtures: $fixture" -ForegroundColor Green
