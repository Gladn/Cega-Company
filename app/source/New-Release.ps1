param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot),[string]$OutputDirectory,[string]$UpdatedDate=(Get-Date -Format 'yyyy-MM-dd'))
$ErrorActionPreference='Stop'
$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$payload=$ReleaseRoot
if (Test-Path -LiteralPath (Join-Path $payload 'app/Common.ps1')) { $payload=Join-Path $payload 'app' }
. (Join-Path $payload 'Common.ps1')
. (Join-Path $payload 'Update.ps1')
$documents=$payload
if ((Split-Path -Leaf $payload) -eq 'app' -and (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $payload) 'START.cmd'))) { $documents=Split-Path -Parent $payload }
if (!$OutputDirectory) { $OutputDirectory=Join-Path $documents 'dist' }
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
& (Join-Path $payload 'source/Build-Translations.ps1') -ReleaseRoot $payload
& (Join-Path $payload 'source/Update-ModList.ps1') -ReleaseRoot $payload -UpdatedDate $UpdatedDate
$runtime=@('CegaCompany.ps1','version.json','Common.ps1','Update.ps1','Remove.ps1','AutoInstall.ps1','Build.ps1','Validation.ps1','Presets.ps1','Compatibility.ps1','MODS.md','CHANGELOG.md','CONFIGURATION.md','COMPATIBILITY.md','KNOWN-ISSUES.md','TESTING.md','LOCALIZATION.md','mods.txt','MODS-LOCK.txt','extras','source')
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
foreach ($legacy in @($false,$true)) {
    $stage=Get-CegaChildPath $OutputDirectory ('stage-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage | Out-Null
    try {
        $target=$stage
        if (!$legacy) { $target=Join-Path $stage 'app'; New-Item -ItemType Directory -Path $target | Out-Null }
        foreach ($name in $runtime) { Copy-Item -LiteralPath (Join-Path $payload $name) -Destination (Join-Path $target $name) -Recurse -Force -ErrorAction Stop }
        foreach ($name in @('START.cmd','README.md','Lethal_Company_Mods.md')) { Copy-Item -LiteralPath (Join-Path $documents $name) -Destination (Join-Path $stage $name) -Force -ErrorAction Stop }
        $config=Get-CegaVersion $target
        $asset=if ($legacy) { 'CegaCompany-Lite.zip' } else { 'CegaCompany.zip' }
        $config.assetName=$asset
        Write-CegaJson (Join-Path $target 'version.json') $config
        # Atomic JSON replacement can produce a backup; it is not part of a release.
        $previous=Join-Path $target 'version.json.previous'
        if (Test-Path -LiteralPath $previous) { Remove-Item -LiteralPath $previous -Force }
        if ($legacy) {
            $readme=Join-Path $stage 'README.md'
            [IO.File]::WriteAllText($readme,[IO.File]::ReadAllText($readme).Replace('](app/',']('),[Text.UTF8Encoding]::new($false))
        }
        & (Join-Path $target 'source/Update-ModList.ps1') -ReleaseRoot $target -UpdatedDate $UpdatedDate
        $files=@(Get-ChildItem -LiteralPath $stage -Recurse -File -Force)
        $entries=@($files | Sort-Object FullName | ForEach-Object { [ordered]@{path=$_.FullName.Substring($stage.Length+1).Replace('\','/');sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()} })
        $manifest=Join-Path $target 'release-manifest.json'
        Write-CegaJson $manifest ([ordered]@{product='Cega Company';schemaVersion=1;version=$config.version;files=$entries})
        $zip=Join-Path $OutputDirectory $asset
        $stream=[IO.File]::Open($zip,[IO.FileMode]::Create,[IO.FileAccess]::ReadWrite)
        $archive=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in @($files)+(Get-Item -LiteralPath $manifest -Force)) {
                $name=$file.FullName.Substring($stage.Length+1).Replace('\','/')
                $entry=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$name,[IO.Compression.CompressionLevel]::Optimal)
                if ($legacy -and $name -notmatch '/' -and (Test-CegaServiceName $name)) { $entry.ExternalAttributes=$entry.ExternalAttributes -bor [int][IO.FileAttributes]::Hidden }
            }
        } finally { $archive.Dispose(); $stream.Dispose() }
        [IO.File]::WriteAllText(($zip+'.sha256'),((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$asset+"`n"),[Text.UTF8Encoding]::new($false))
        $check=Get-CegaChildPath $OutputDirectory ('verify-'+[guid]::NewGuid().ToString('N'))
        try {
            Test-CegaArchiveHash $zip ($zip+'.sha256') ''
            Expand-CegaRelease $zip $check
            Test-CegaReleaseFiles $check $config.version $config.repository | Out-Null
            if ((Get-FileHash (Join-Path $stage 'Lethal_Company_Mods.md')).Hash -ne (Get-FileHash (Join-Path $check 'Lethal_Company_Mods.md')).Hash) { throw 'ZIP contains a stale mod list.' }
            if (!$legacy) {
                $names=@((Get-ChildItem -LiteralPath $check -Force).Name | Sort-Object)
                if (($names -join '|') -ne 'app|Lethal_Company_Mods.md|README.md|START.cmd') { throw 'Clean ZIP has unexpected root entries.' }
            }
        } finally { if (Test-Path -LiteralPath $check) { Remove-Item -LiteralPath (Get-CegaChildPath $OutputDirectory (Split-Path -Leaf $check)) -Recurse -Force } }
        Write-Host "READY: Cega Company $($config.version), $zip"
    } finally { Remove-Item -LiteralPath (Get-CegaChildPath $OutputDirectory (Split-Path -Leaf $stage)) -Recurse -Force }
}
