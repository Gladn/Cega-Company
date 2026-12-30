param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot),[string]$OutputDirectory,[string]$UpdatedDate=(Get-Date -Format 'yyyy-MM-dd'),[string]$PrebuiltCliDirectory)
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
& (Join-Path $payload 'source/Build-PluginIntegrity.ps1') -ReleaseRoot $payload -Verify
& (Join-Path $payload 'source/Build-Translations.ps1') -ReleaseRoot $payload
& (Join-Path $payload 'source/Update-ModList.ps1') -ReleaseRoot $payload -UpdatedDate $UpdatedDate
$runtime=@('CegaCompany.ps1','version.json','Common.ps1','Update.ps1','Remove.ps1','AutoInstall.ps1','Build.ps1','Validation.ps1','Presets.ps1','Compatibility.ps1','MODS.md','CHANGELOG.md','CONFIGURATION.md','COMPATIBILITY.md','KNOWN-ISSUES.md','RUNTIME-VERIFICATION.md','TESTING.md','LOCALIZATION.md','THIRD_PARTY_NOTICES.md','mods.txt','MODS-LOCK.txt','extras','source')
$license=Join-Path $documents 'LICENSE'
if (!(Test-Path -LiteralPath $license -PathType Leaf)) { $license=Join-Path $payload 'LICENSE' }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$stage=Get-CegaChildPath $OutputDirectory ('stage-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    $target=Join-Path $stage 'app'
    New-Item -ItemType Directory -Path $target | Out-Null
    foreach ($name in $runtime) { Copy-Item -LiteralPath (Join-Path $payload $name) -Destination (Join-Path $target $name) -Recurse -Force -ErrorAction Stop }
    # Developer-only bridge installer lives in source control, outside the player manifest.
    $bridgeTest = Join-Path $target 'source/Test-Install-SpectatorBodyCam.ps1'
    if (Test-Path -LiteralPath $bridgeTest -PathType Leaf) { Remove-Item -LiteralPath $bridgeTest -ErrorAction Stop }
    & (Join-Path $target 'source/Build-PluginIntegrity.ps1') -ReleaseRoot $target -Verify
    Get-ChildItem -LiteralPath (Join-Path $target 'source\CEGA.Uncanny\Audio\Horror') -Filter *.wav -File -ErrorAction SilentlyContinue | Remove-Item -Force
    # Horror clips ship inside CEGAUncanny.dll. Loose wav files are source for that build, not release audio.
    $cliOut = Join-Path $target 'installer'
    if ($PrebuiltCliDirectory) {
        foreach ($name in @('CEGA.Cli.exe','CEGA.Cli.dll','CEGA.Cli.runtimeconfig.json','CEGA.Core.dll')) {
            if (!(Test-Path -LiteralPath (Join-Path $PrebuiltCliDirectory $name) -PathType Leaf)) { throw "Missing prebuilt CLI file: $name" }
        }
        Copy-Item -LiteralPath $PrebuiltCliDirectory -Destination $cliOut -Recurse
    } else {
        $repoRoot = if ((Split-Path -Leaf $payload) -eq 'app') { Split-Path -Parent $payload } else { $payload }
        $cliProject = Join-Path $repoRoot 'installer\src\CEGA.Cli\CEGA.Cli.csproj'
        if (!(Test-Path -LiteralPath $cliProject -PathType Leaf)) { throw 'C# installer project is missing.' }
        & dotnet publish $cliProject -c Release -r win-x64 --self-contained false -p:UseAppHost=true -o $cliOut --nologo
        if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath (Join-Path $cliOut 'CEGA.Cli.exe') -PathType Leaf)) { throw 'C# installer publish failed.' }
        Get-ChildItem -LiteralPath $cliOut -Recurse -File -Force | Where-Object { $_.Extension -in '.pdb','.xml' } | Remove-Item -Force
    }
    Copy-Item -LiteralPath $license -Destination (Join-Path $target 'LICENSE') -ErrorAction Stop
    foreach ($name in @('START.cmd','README.md','Lethal_Company_Mods.md')) { Copy-Item -LiteralPath (Join-Path $documents $name) -Destination (Join-Path $stage $name) -Force -ErrorAction Stop }
    $config=Get-CegaVersion $target
    if ($config.assetName -ne 'CegaCompany.zip') { throw 'Expected CegaCompany.zip in version.json.' }
    $asset=$config.assetName
    & (Join-Path $target 'source/Update-ModList.ps1') -ReleaseRoot $target -UpdatedDate $UpdatedDate
    $files=@(Get-ChildItem -LiteralPath $stage -Recurse -File -Force)
    $leaked=@($files | Where-Object {
        $relative=$_.FullName.Substring($stage.Length+1).Replace('\','/')
        $relative -match '(^|/)RUN-[^/]*-TEST\.cmd$' -or $relative -match '(^|/)Test-[^/]+\.ps1$'
    })
    if ($leaked.Count) { throw 'Test launchers cannot be packed into a release ZIP.' }
    $entries=@($files | Sort-Object FullName | ForEach-Object { [ordered]@{path=$_.FullName.Substring($stage.Length+1).Replace('\','/');sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()} })
    $manifest=Join-Path $target 'release-manifest.json'
    Write-CegaJson $manifest ([ordered]@{product='Cega Company';schemaVersion=1;version=$config.version;files=$entries})
    $zip=Join-Path $OutputDirectory $asset
    $stream=[IO.File]::Open($zip,[IO.FileMode]::Create,[IO.FileAccess]::ReadWrite)
    $archive=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    try {
        # Fixed entry time and sorted names keep two archives from the same tree identical.
        $stamp=[DateTimeOffset]::new(2020,1,1,0,0,0,[TimeSpan]::Zero)
        foreach ($file in @($files | Sort-Object FullName)+(Get-Item -LiteralPath $manifest -Force)) {
            $name=$file.FullName.Substring($stage.Length+1).Replace('\','/')
            $entry=$archive.CreateEntry($name,[IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime=$stamp
            $sourceStream=[IO.File]::OpenRead($file.FullName)
            try { $packed=$entry.Open(); try { $sourceStream.CopyTo($packed) } finally { $packed.Dispose() } } finally { $sourceStream.Dispose() }
        }
    } finally { $archive.Dispose(); $stream.Dispose() }
    [IO.File]::WriteAllText(($zip+'.sha256'),((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$asset+"`n"),[Text.UTF8Encoding]::new($false))
    $check=Get-CegaChildPath $OutputDirectory ('verify-'+[guid]::NewGuid().ToString('N'))
    try {
        Test-CegaArchiveHash $zip ($zip+'.sha256') ''
        Expand-CegaRelease $zip $check
        Test-CegaReleaseFiles $check $config.version $config.repository | Out-Null
        & (Join-Path $check 'app/source/Build-PluginIntegrity.ps1') -ReleaseRoot (Join-Path $check 'app') -Verify
        if ((Get-FileHash (Join-Path $stage 'Lethal_Company_Mods.md')).Hash -ne (Get-FileHash (Join-Path $check 'Lethal_Company_Mods.md')).Hash) { throw 'ZIP contains a stale mod list.' }
        $names=@((Get-ChildItem -LiteralPath $check -Force).Name | Sort-Object)
        if (($names -join '|') -ne 'app|Lethal_Company_Mods.md|README.md|START.cmd') { throw 'Clean ZIP has unexpected root entries.' }
    } finally { if (Test-Path -LiteralPath $check) { Remove-Item -LiteralPath (Get-CegaChildPath $OutputDirectory (Split-Path -Leaf $check)) -Recurse -Force } }
    Write-Host "READY: Cega Company $($config.version), $zip"
} finally { Remove-Item -LiteralPath (Get-CegaChildPath $OutputDirectory (Split-Path -Leaf $stage)) -Recurse -Force }
