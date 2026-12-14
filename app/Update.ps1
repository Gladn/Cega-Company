. (Join-Path $PSScriptRoot 'Common.ps1')

function Get-CegaLatestRelease($Config) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $headers = @{ 'User-Agent' = 'CegaCompany/'+$Config.version; Accept = 'application/vnd.github+json' }
    $release = Invoke-RestMethod -Uri ('https://api.github.com/repos/'+$Config.repository+'/releases/latest') -Headers $headers -TimeoutSec 15 -ErrorAction Stop
    if ($release.draft -or $release.prerelease) { throw 'GitHub returned an unpublished or prerelease build.' }
    $tag = [string]$release.tag_name
    $version = $tag -replace '^v',''
    if ($version -notmatch '^\d+\.\d{2,}(\.\d+)?$') { throw "Unsupported release tag: $tag" }
    $zip = @($release.assets | Where-Object name -eq 'CegaCompany.zip')
    $hash = @($release.assets | Where-Object name -eq 'CegaCompany.zip.sha256')
    if ($zip.Count -ne 1 -or $hash.Count -ne 1) { throw 'GitHub release must contain CegaCompany.zip and its SHA256 file.' }
    $prefix = 'https://github.com/'+$Config.repository+'/releases/download/'
    foreach ($asset in @($zip[0],$hash[0])) {
        if (![string]$asset.browser_download_url -or !$asset.browser_download_url.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected release asset URL.' }
    }
    [pscustomobject]@{ Version=$version; Tag=$tag; ZipUrl=$zip[0].browser_download_url; HashUrl=$hash[0].browser_download_url; Url=$release.html_url; Digest=$zip[0].digest }
}

function Get-CegaDownload([string]$Url, [string]$Path) {
    Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $Path -Headers @{ 'User-Agent'='CegaCompany' } -TimeoutSec 1800 -ErrorAction Stop
}

function Test-CegaArchiveHash([string]$Zip, [string]$Checksum, [string]$Digest) {
    $value = [IO.File]::ReadAllText($Checksum).Trim()
    if ($value -notmatch '^([A-Fa-f0-9]{64})(\s+\*?CegaCompany(?:-Lite)?\.zip)?$') { throw 'Invalid SHA256 checksum file.' }
    $expected = $Matches[1]
    $actual = (Get-FileHash -LiteralPath $Zip -Algorithm SHA256).Hash
    if ($actual -ine $expected) { throw 'Downloaded ZIP checksum mismatch; update stopped.' }
    if ($Digest -and $Digest -notmatch ('(?i)^sha256:'+ $actual+'$')) { throw 'GitHub asset digest mismatch.' }
}

function Expand-CegaRelease([string]$Zip, [string]$Destination) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $Destination=[IO.Path]::GetFullPath($Destination)
    if (Test-Path -LiteralPath $Destination) { throw 'Update extraction destination must be new.' }
    New-Item -ItemType Directory -Path $Destination | Out-Null
    $archive = [IO.Compression.ZipFile]::OpenRead($Zip)
    try {
        if ($archive.Entries.Count -gt 5000) { throw 'Too many ZIP entries.' }
        $seen = @{}; [long]$total = 0
        foreach ($entry in $archive.Entries) {
            $relative = $entry.FullName.Replace('\','/').TrimEnd('/')
            if (!$relative) { continue }
            $target = Get-CegaChildPath $Destination $relative
            if ($seen.ContainsKey($relative)) { throw "Duplicate ZIP entry: $relative" }
            $seen[$relative]=$true
            $total += $entry.Length
            if ($total -gt 209715200) { throw 'Release ZIP is too large after extraction.' }
            if (($entry.ExternalAttributes -band 0x400) -ne 0 -or (($entry.ExternalAttributes -shr 16) -band 0xF000) -eq 0xA000) { throw 'ZIP links are not supported.' }
            if (!$entry.Name) { New-Item -ItemType Directory -Path $target -Force | Out-Null; continue }
            New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$target,$false)
        }
    } finally { $archive.Dispose() }
    Set-CegaReleaseVisibility $Destination
}

function Test-CegaReleaseFiles([string]$Root, [string]$Version, [string]$Repository) {
    $Root=(Resolve-Path -LiteralPath $Root).ProviderPath
    $config = Get-CegaVersion $Root
    if ($config.version -ne $Version -or $config.repository -cne $Repository) { throw 'Release version/repository does not match GitHub.' }
    $payload=Get-CegaPayloadRoot $Root
    $prefix=if ($payload -ine $Root) { 'app/' } else { '' }
    $manifestPath=$prefix+'release-manifest.json'
    $manifest = Get-Content -LiteralPath (Join-Path $Root $manifestPath) -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.product -ne 'Cega Company' -or $manifest.version -ne $Version -or $manifest.schemaVersion -ne 1) { throw 'Invalid release file manifest.' }
    $seen=@{}
    foreach ($entry in $manifest.files) {
        if ($seen.ContainsKey($entry.path)) { throw 'Duplicate release manifest file.' }
        $seen[$entry.path]=$true
        if ($entry.path -match '(^|/)(package-cache|Cache|\.cega|\.git)(/|$)' -or $entry.path -match '\.(mp3|ogg|wav|zip)$') { throw 'Unexpected cache/audio in Lite release.' }
        $path = Get-CegaChildPath $Root $entry.path
        if ($entry.sha256 -notmatch '^[A-Fa-f0-9]{64}$' -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $entry.sha256) { throw "Release file checksum mismatch: $($entry.path)" }
    }
    foreach ($file in Get-ChildItem -LiteralPath $Root -Recurse -File -Force) {
        $relative=$file.FullName.Substring($Root.TrimEnd('\').Length+1).Replace('\','/')
        if ($relative -ne $manifestPath -and !$seen.ContainsKey($relative)) { throw "Unexpected release file: $relative" }
    }
    foreach ($required in @('CegaCompany.ps1','Build.ps1','AutoInstall.ps1','Remove.ps1','Common.ps1','Update.ps1','Compatibility.ps1','Validation.ps1','Presets.ps1','README.md','MODS-LOCK.txt','mods.txt','Lethal_Company_Mods.md','version.json','START.cmd')) {
        $path=$required
        if ($required -notin @('START.cmd','README.md','Lethal_Company_Mods.md')) { $path=$prefix+$required }
        if (!$seen.ContainsKey($path)) { throw "Required release file missing: $path" }
    }
    return $config
}

function Invoke-CegaReleaseInstall([string]$ReleaseRoot, [string]$Game, [string]$Cache) {
    & powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File (Join-Path (Get-CegaPayloadRoot $ReleaseRoot) 'Build.ps1') -GamePath $Game -DownloadCache $Cache | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'New release installation failed. The previous active installer is retained.' }
}

function Sync-CegaPublicDocuments([string]$ApplicationHome, [string]$ReleaseRoot) {
    $documentHome=Get-CegaPublicHome $ApplicationHome
    $payload=Get-CegaPayloadRoot $ReleaseRoot
    if ($payload -ine $ReleaseRoot) {
        $manifestRelative='app/release-manifest.json'
    } else {
        $manifestRelative='release-manifest.json'
        $parent=Split-Path -Parent $payload
        if ((Get-CegaPayloadRoot $parent) -ieq $payload) {
            $ReleaseRoot=$parent
            $manifestRelative='app/release-manifest.json'
        }
    }
    if ([IO.Path]::GetFullPath($documentHome).TrimEnd('\') -ieq [IO.Path]::GetFullPath($ReleaseRoot).TrimEnd('\')) { return }
    $manifestPath=Get-CegaChildPath $ReleaseRoot $manifestRelative
    $manifest=Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.product -ne 'Cega Company' -or $manifest.schemaVersion -ne 1 -or
        $manifest.version -ne (Get-CegaVersion $ReleaseRoot).version) { throw 'Invalid release document manifest.' }

    $documents=foreach ($name in @('Lethal_Company_Mods.md','README.md')) {
        $source=Get-CegaChildPath $ReleaseRoot $name
        $destination=Get-CegaChildPath $documentHome $name
        $entries=@($manifest.files | Where-Object path -ceq $name)
        if ($entries.Count -ne 1 -or $entries[0].sha256 -ine (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash) {
            throw "Release document checksum mismatch: $name"
        }
        if (Test-Path -LiteralPath $destination -PathType Container) { throw "Document path is a directory: $destination" }
        [pscustomobject]@{Name=$name; Source=$source; Destination=$destination; Hash=$entries[0].sha256}
    }
    foreach ($document in $documents) {
        if ([IO.File]::Exists($document.Destination) -and
            (Get-FileHash -LiteralPath $document.Destination -Algorithm SHA256).Hash -ieq $document.Hash) { continue }
        $temporary=Get-CegaChildPath $documentHome ('.cega-doc-'+[guid]::NewGuid().ToString('N')+'.tmp')
        try {
            [IO.File]::Copy($document.Source, $temporary)
            if ((Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash -ine $document.Hash) {
                throw "Could not verify copied document: $($document.Name)"
            }
            if ([IO.File]::Exists($document.Destination)) {
                [IO.File]::Replace($temporary, $document.Destination, [NullString]::Value)
            } else {
                [IO.File]::Move($temporary, $document.Destination)
            }
        } finally {
            if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
        }
    }
}

function Install-CegaUpdate([string]$ApplicationHome, [string]$CurrentRoot, [string]$Game) {
    $config = Get-CegaVersion $CurrentRoot
    $latest = Get-CegaLatestRelease $config
    if ([version]$latest.Version -le [version]$config.version) {
        Sync-CegaPublicDocuments $ApplicationHome $CurrentRoot
        Write-Host "Установщик уже актуален: $($config.version)."
        if ((Get-CegaInstalledVersion $Game) -ne $config.version) {
            $cache=Get-CegaChildPath $ApplicationHome 'package-cache'
            New-Item -ItemType Directory -Path $cache -Force | Out-Null
            Invoke-CegaReleaseInstall $CurrentRoot $Game $cache
            return $CurrentRoot
        }
        return $null
    }
    Write-Host "GitHub: $($config.version) -> $($latest.Version). Скачивание и проверка..." -ForegroundColor Cyan
    $stateRoot=Get-CegaChildPath $ApplicationHome '.cega'
    New-Item -ItemType Directory -Path $stateRoot -Force | Out-Null
    $work=Get-CegaChildPath $ApplicationHome ('.cega/download-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $work | Out-Null
    $zip=Join-Path $work 'CegaCompany.zip'
    $checksum=$zip+'.sha256'
    Get-CegaDownload $latest.ZipUrl $zip
    Get-CegaDownload $latest.HashUrl $checksum
    Test-CegaArchiveHash $zip $checksum $latest.Digest
    $relative='.cega/releases/'+$latest.Version+'-'+[guid]::NewGuid().ToString('N').Substring(0,8)
    $next=Get-CegaChildPath $ApplicationHome $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $next) -Force | Out-Null
    Expand-CegaRelease $zip $next
    Test-CegaReleaseFiles $next $latest.Version $config.repository | Out-Null
    $cache=Get-CegaChildPath $ApplicationHome 'package-cache'
    New-Item -ItemType Directory -Path $cache -Force | Out-Null
    Invoke-CegaReleaseInstall $next $Game $cache
    # Do not switch the startup pointer if downloading, verification or installation failed.
    Write-CegaJson (Join-Path $stateRoot 'active.json') ([ordered]@{version=$latest.Version;relativePath=$relative;activatedAtUtc=[DateTime]::UtcNow.ToString('o')})
    Sync-CegaPublicDocuments $ApplicationHome $next
    Set-CegaReleaseVisibility $ApplicationHome
    Write-Host "ГОТОВО: установлена Cega Company $($latest.Version)." -ForegroundColor Green
    return $next
}
