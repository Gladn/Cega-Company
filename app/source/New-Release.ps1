param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot), [string]$OutputDirectory, [string]$UpdatedDate=(Get-Date -Format 'yyyy-MM-dd'))
$ErrorActionPreference='Stop'
$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
if (Test-Path -LiteralPath (Join-Path $ReleaseRoot 'app/.source-layout')) { $ReleaseRoot=Join-Path $ReleaseRoot 'app' }
if (Test-Path -LiteralPath (Join-Path $ReleaseRoot '.source-layout')) {
    # Repository layout is compact; retain the flat release format for older updaters.
    $repositoryRoot=Split-Path -Parent $ReleaseRoot
    if (!$OutputDirectory) { $OutputDirectory=Join-Path $repositoryRoot 'dist' }
    $OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
    . (Join-Path $ReleaseRoot 'Common.ps1')
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
    $stage=Get-CegaChildPath $OutputDirectory ('stage-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage | Out-Null
    try {
        & (Join-Path $PSScriptRoot 'Update-ModList.ps1') -ReleaseRoot $ReleaseRoot -UpdatedDate $UpdatedDate
        foreach ($name in @('CegaCompany.ps1','version.json','Common.ps1','Update.ps1','Remove.ps1','AutoInstall.ps1','Build.ps1','Validation.ps1','Presets.ps1','Compatibility.ps1','COMPATIBILITY.md','mods.txt','MODS-LOCK.txt','extras','source')) {
            Copy-Item -LiteralPath (Join-Path $ReleaseRoot $name) -Destination (Join-Path $stage $name) -Recurse -Force -ErrorAction Stop
        }
        foreach ($name in @('START.cmd','README.md','Lethal_Company_Mods.md')) {
            Copy-Item -LiteralPath (Join-Path $repositoryRoot $name) -Destination (Join-Path $stage $name) -Force -ErrorAction Stop
        }
        $readme=Join-Path $stage 'README.md'
        [IO.File]::WriteAllText($readme,[IO.File]::ReadAllText($readme).Replace('](app/',']('),[Text.UTF8Encoding]::new($false))
        & (Join-Path $PSScriptRoot 'New-Release.ps1') -ReleaseRoot $stage -OutputDirectory $OutputDirectory -UpdatedDate $UpdatedDate
    } finally {
        $safeStage=Get-CegaChildPath $OutputDirectory (Split-Path -Leaf $stage)
        Remove-Item -LiteralPath $safeStage -Recurse -Force -ErrorAction Stop
    }
    return
}
if (!$OutputDirectory) { $OutputDirectory=Join-Path $ReleaseRoot 'dist' }
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
. (Join-Path $ReleaseRoot 'Common.ps1')
. (Join-Path $ReleaseRoot 'Update.ps1')
$config=Get-CegaVersion $ReleaseRoot
& (Join-Path $ReleaseRoot 'source/Update-ModList.ps1') -ReleaseRoot $ReleaseRoot -UpdatedDate $UpdatedDate
$names=@('CegaCompany.ps1','START.cmd','README.md','version.json','Common.ps1','Update.ps1','Remove.ps1','AutoInstall.ps1','Build.ps1','Validation.ps1','Presets.ps1','Compatibility.ps1','COMPATIBILITY.md','mods.txt','MODS-LOCK.txt','Lethal_Company_Mods.md','extras','source')
$files=@()
foreach ($name in $names) {
    $path=Join-Path $ReleaseRoot $name
    if (!(Test-Path -LiteralPath $path)) { throw "Release file missing: $name" }
    if (Test-Path -LiteralPath $path -PathType Container) { $files+=@(Get-ChildItem -LiteralPath $path -Recurse -File -Force) }
    else { $files+=Get-Item -LiteralPath $path -Force }
}
$entries=@($files | Sort-Object FullName | ForEach-Object {
    [ordered]@{path=$_.FullName.Substring($ReleaseRoot.Length+1).Replace('\','/');sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}
})
Write-CegaJson (Join-Path $ReleaseRoot 'release-manifest.json') ([ordered]@{product='Cega Company';schemaVersion=1;version=$config.version;files=$entries})
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$zip=Join-Path $OutputDirectory $config.assetName
# Create entries explicitly: Compress-Archive skips files marked Hidden on Windows.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$stream=[IO.File]::Open($zip,[IO.FileMode]::Create,[IO.FileAccess]::ReadWrite)
$archive=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in @($files)+(Get-Item -LiteralPath (Join-Path $ReleaseRoot 'release-manifest.json') -Force)) {
        $name=$file.FullName.Substring($ReleaseRoot.Length+1).Replace('\','/')
        $entry=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$name,[IO.Compression.CompressionLevel]::Optimal)
        if ($name -notmatch '/' -and (Test-CegaServiceName $name)) {
            $entry.ExternalAttributes=$entry.ExternalAttributes -bor [int][IO.FileAttributes]::Hidden
        }
    }
    foreach ($directory in @('extras/','source/')) {
        $entry=$archive.CreateEntry($directory)
        $entry.ExternalAttributes=[int][IO.FileAttributes]::Directory -bor [int][IO.FileAttributes]::Hidden
    }
} finally { $archive.Dispose(); $stream.Dispose() }
[IO.File]::WriteAllText(($zip+'.sha256'),((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$config.assetName+"`n"),[Text.UTF8Encoding]::new($false))
$check=Join-Path $OutputDirectory ('verify-'+[guid]::NewGuid().ToString('N'))
try {
    Test-CegaArchiveHash $zip ($zip+'.sha256') ''
    Expand-CegaRelease $zip $check
    Test-CegaReleaseFiles $check $config.version $config.repository | Out-Null
    $original=Get-FileHash -LiteralPath (Join-Path $ReleaseRoot 'Lethal_Company_Mods.md')
    if ($original.Hash -ne (Get-FileHash -LiteralPath (Join-Path $check 'Lethal_Company_Mods.md')).Hash) { throw 'ZIP contains a stale mod list.' }
} finally {
    if (Test-Path -LiteralPath $check) {
        $checked=Get-CegaChildPath ([IO.Path]::GetFullPath($OutputDirectory)) (Split-Path -Leaf $check)
        Remove-Item -LiteralPath $checked -Recurse -Force
    }
}
Write-Host "READY: Cega Company $($config.version), $zip" -ForegroundColor Green
