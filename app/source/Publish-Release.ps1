param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'

$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
. (Join-Path $ReleaseRoot 'Common.ps1')
. (Join-Path $PSScriptRoot 'PackageCache.ps1')

$config=Get-CegaVersion $ReleaseRoot
$artifactRoot=$ReleaseRoot
if (Test-Path -LiteralPath (Join-Path $ReleaseRoot '.source-layout')) { $artifactRoot=Split-Path -Parent $ReleaseRoot }
$artifactDirectory=Join-Path $artifactRoot 'dist'
Push-Location $ReleaseRoot
try {
    & gh auth status
    if ($LASTEXITCODE -ne 0) { throw 'Run gh auth login first.' }
    $dirty=@(& git status --porcelain)
    if ($LASTEXITCODE -ne 0 -or $dirty.Count) { throw 'Commit the reviewed release files before publishing.' }
    $commit=(& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'No release commit found.' }
    $repoRoot=Split-Path -Parent $ReleaseRoot
    foreach ($tree in @($ReleaseRoot, $repoRoot)) {
        $launchers=@(Get-ChildItem -LiteralPath $tree -File -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -like 'RUN-*-TEST.cmd' -or $_.Name -like 'Test-*.ps1' })
        if ($launchers.Count) { throw "Release blocked: move $($launchers[0].Name) back to the pull request. Test launchers are not released." }
    }
    foreach ($workflow in @('gameplay.yml','diagnostics.yml','installer.yml')) {
        $history = & gh run list --repo $config.repository --workflow $workflow --branch main --commit $commit --limit 1 --json headSha,status,conclusion,url
        if ($LASTEXITCODE -ne 0) { throw "Could not verify $workflow for $commit." }
        $run = @($history | ConvertFrom-Json | Where-Object { $_.headSha -eq $commit }) | Select-Object -First 1
        if (!$run -or $run.status -ne 'completed' -or $run.conclusion -ne 'success') {
            throw "Release blocked: $workflow must pass on $commit. $($run.url)"
        }
    }
    & (Join-Path $PSScriptRoot 'New-Release.ps1') -ReleaseRoot $ReleaseRoot -OutputDirectory $artifactDirectory
    $dirty=@(& git status --porcelain)
    if ($dirty.Count) { throw 'Packaging regenerated tracked files. Review and commit them, then publish again.' }
    $tag='v'+$config.version
    $notes=Join-Path $artifactDirectory 'release-notes.md'
    [IO.File]::WriteAllText($notes,(Get-CegaReleaseNotes $ReleaseRoot),[Text.UTF8Encoding]::new($false))
    $zip=Join-Path $artifactDirectory $config.assetName
    & git push origin HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot publish the release commit to origin.' }
    & gh release create $tag $zip ($zip+'.sha256') --repo $config.repository --target $commit --title ('Cega Company '+$config.version) --notes-file $notes --latest
    if ($LASTEXITCODE -ne 0) { throw 'GitHub release publication failed.' }
    Show-CegaPackageCacheStatus $ReleaseRoot
    Write-Host 'ГОТОВО: релиз опубликован.' -ForegroundColor Green
} finally { Pop-Location }
