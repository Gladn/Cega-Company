param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'

$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
. (Join-Path $ReleaseRoot 'Common.ps1')
. (Join-Path $PSScriptRoot 'PackageCache.ps1')

function Get-CegaReleaseNotes([string]$ChangelogPath, [string]$Version) {
    if (!(Test-Path -LiteralPath $ChangelogPath)) { throw 'CHANGELOG.md is missing.' }
    $lines = [IO.File]::ReadAllLines($ChangelogPath)
    $start = -1
    $heading = '^## \[' + [regex]::Escape($Version) + '\] — \d{4}-\d{2}-\d{2}$'
    for ($i = 0; $i -lt $lines.Length; $i++) {
        if ($lines[$i] -match $heading) { $start = $i; break }
    }
    if ($start -lt 0) { throw "CHANGELOG.md has no section for $Version." }
    $body = New-Object System.Collections.Generic.List[string]
    for ($i = $start + 1; $i -lt $lines.Length; $i++) {
        if ($lines[$i] -match '^## \[') { break }
        $body.Add($lines[$i])
    }
    while ($body.Count -gt 0 -and [string]::IsNullOrWhiteSpace($body[0])) { $body.RemoveAt(0) }
    while ($body.Count -gt 0 -and [string]::IsNullOrWhiteSpace($body[$body.Count - 1])) { $body.RemoveAt($body.Count - 1) }
    $text = ($body.ToArray() -join "`n").Trim()
    if ($text -notmatch '(?m)^### (Добавлено|Изменено|Исправлено|Удалено)\s*$') { throw 'The changelog section has no player headings.' }
    if ($text -notmatch '(?m)^- \S') { throw 'The changelog section has no bullets.' }
    return "# Cega Company $Version`n`n$text`n"
}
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
    & (Join-Path $PSScriptRoot 'New-Release.ps1') -ReleaseRoot $ReleaseRoot -OutputDirectory $artifactDirectory -PowerShellOnly
    $dirty=@(& git status --porcelain)
    if ($dirty.Count) { throw 'Packaging regenerated tracked files. Review and commit them, then publish again.' }
    $tag='v'+$config.version
    $notes=Join-Path $artifactDirectory 'release-notes.md'
    [IO.File]::WriteAllText($notes,(Get-CegaReleaseNotes (Join-Path $ReleaseRoot 'CHANGELOG.md') $config.version),[Text.UTF8Encoding]::new($false))
    $zip=Join-Path $artifactDirectory $config.assetName
    $powerShellZip=Join-Path $artifactDirectory 'CegaCompany-PowerShell.zip'
    & git push origin HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot publish the release commit to origin.' }
    & gh release create $tag $zip ($zip+'.sha256') $powerShellZip ($powerShellZip+'.sha256') --repo $config.repository --target $commit --title ('Cega Company '+$config.version) --notes-file $notes --latest
    if ($LASTEXITCODE -ne 0) { throw 'GitHub release publication failed.' }
    Show-CegaPackageCacheStatus $ReleaseRoot
    Write-Host 'ГОТОВО: релиз опубликован.' -ForegroundColor Green
} finally { Pop-Location }
