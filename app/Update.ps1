. (Join-Path $PSScriptRoot 'Common.ps1')

function Convert-CegaGitHubRelease($Config, $Release) {
    if (!$Release -or $Release.draft -or $Release.prerelease) { return $null }
    $tag = [string]$Release.tag_name
    $version = $tag -replace '^v',''
    if ($version -notmatch '^\d+\.\d{2,}(\.\d+)?$') { return $null }
    $zipName = 'CegaCompany.zip'
    $hashName = 'CegaCompany.zip.sha256'
    if ($env:CEGA_POWERSHELL_ONLY -eq '1') {
        $powerShellZip = @($Release.assets | Where-Object { $_.name -eq 'CegaCompany-PowerShell.zip' })
        $powerShellHash = @($Release.assets | Where-Object { $_.name -eq 'CegaCompany-PowerShell.zip.sha256' })
        if ($powerShellZip.Count -eq 1 -and $powerShellHash.Count -eq 1) {
            $zipName = 'CegaCompany-PowerShell.zip'
            $hashName = 'CegaCompany-PowerShell.zip.sha256'
        }
    }
    $zip = @($Release.assets | Where-Object { $_.name -eq $zipName })
    $hash = @($Release.assets | Where-Object { $_.name -eq $hashName })
    if ($zip.Count -ne 1 -or $hash.Count -ne 1) { return $null }
    $prefix = 'https://github.com/' + $Config.repository + '/releases/download/'
    foreach ($asset in @($zip[0], $hash[0])) {
        if (![string]$asset.browser_download_url -or !$asset.browser_download_url.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { return $null }
    }
    return [pscustomobject]@{ Version = $version; Tag = $tag; ZipUrl = $zip[0].browser_download_url; HashUrl = $hash[0].browser_download_url; Url = [string]$Release.html_url; Digest = $zip[0].digest }
}

function Get-CegaPublishedReleases($Config) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $headers = @{ 'User-Agent' = 'CegaCompany/' + $Config.version; Accept = 'application/vnd.github+json' }
    $uri = 'https://api.github.com/repos/' + $Config.repository + '/releases?per_page=100'
    $page = @(Invoke-RestMethod -Uri $uri -Headers $headers -TimeoutSec 20 -ErrorAction Stop)
    $found = @()
    foreach ($release in $page) {
        $parsed = Convert-CegaGitHubRelease $Config $release
        if ($parsed) { $found += $parsed }
    }
    return @($found | Sort-Object @{ Expression = { [version]$_.Version }; Descending = $true })
}

function Find-CegaStoredRelease([string]$ApplicationHome, [string]$Version, [string]$Repository) {
    $releaseRoot = Get-CegaChildPath $ApplicationHome '.cega/releases'
    if (Test-Path -LiteralPath $releaseRoot -PathType Container) {
        foreach ($dir in @(Get-ChildItem -LiteralPath $releaseRoot -Force -Directory | Sort-Object LastWriteTimeUtc -Descending)) {
            if ($dir.Name -notmatch '^[A-Za-z0-9.-]+$' -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { continue }
            try { $info = Get-CegaVersion $dir.FullName } catch { continue }
            if ([string]$info.version -ne $Version -or [string]$info.repository -cne $Repository) { continue }
            return [pscustomobject]@{ ReleaseRoot = $dir.FullName; Relative = ('.cega/releases/' + $dir.Name) }
        }
    }
    $home = [IO.Path]::GetFullPath((Get-CegaPayloadRoot $ApplicationHome)).TrimEnd('\')
    if (Test-Path -LiteralPath (Join-Path $home 'version.json') -PathType Leaf) {
        try { $info = Get-CegaVersion $home } catch { $info = $null }
        if ($info -and [string]$info.version -eq $Version -and [string]$info.repository -ceq $Repository) {
            return [pscustomobject]@{ ReleaseRoot = (Get-CegaPublicHome $ApplicationHome); Relative = $null }
        }
    }
    return $null
}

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
    if ($env:CEGA_POWERSHELL_ONLY -eq '1') {
        $powerShellZip = @($release.assets | Where-Object name -eq 'CegaCompany-PowerShell.zip')
        $powerShellHash = @($release.assets | Where-Object name -eq 'CegaCompany-PowerShell.zip.sha256')
        if ($powerShellZip.Count -eq 1 -and $powerShellHash.Count -eq 1) {
            $zip = $powerShellZip
            $hash = $powerShellHash
        }
    }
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
    if ($value -notmatch '^([A-Fa-f0-9]{64})(\s+\*?CegaCompany(?:-Lite|-PowerShell)?\.zip)?$') { throw 'Invalid SHA256 checksum file.' }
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
        if ($entry.path -match '(^|/)(package-cache|Cache|\.cega|\.git)(/|$)' -or $entry.path -match '\.(mp3|ogg|wav|zip)$') { throw 'Unexpected cache/audio in release.' }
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

function Invoke-CegaReleaseInstall([string]$ReleaseRoot, [string]$Game, [string]$Cache, [switch]$UseCegaPackageCache) {
    $arguments=@('-NoLogo','-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path (Get-CegaPayloadRoot $ReleaseRoot) 'Build.ps1'),'-GamePath',$Game,'-DownloadCache',$Cache)
    if ($UseCegaPackageCache) { $arguments += '-UseCegaPackageCache' }
    & powershell.exe @arguments | Out-Host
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

function Get-CegaReleaseLockHash([string]$ReleaseRoot) {
    $lock = Join-Path (Get-CegaPayloadRoot $ReleaseRoot) 'MODS-LOCK.txt'
    if (!(Test-Path -LiteralPath $lock -PathType Leaf)) { return $null }
    return (Get-FileHash -LiteralPath $lock -Algorithm SHA256).Hash
}

function Get-CegaInstallId([string]$Version, [string]$ModLockHash) {
    if ($ModLockHash) { return $Version + ':' + $ModLockHash }
    return $Version
}

function Test-CegaInstallApplied([string]$Game, [string]$Version, [string]$ModLockHash) {
    if (!$Game) { return $false }
    $receiptPath = Join-Path $Game 'CegaCompany-install.json'
    if (!(Test-Path -LiteralPath $receiptPath -PathType Leaf)) { return $false }
    try { $data = Get-Content -LiteralPath $receiptPath -Raw -Encoding UTF8 | ConvertFrom-Json }
    catch { return $false }
    if ($data.product -ne 'Cega Company' -or [string]$data.version -ne $Version) { return $false }
    if ($data.schemaVersion -and [int]$data.schemaVersion -ne 1) { return $false }
    if ($ModLockHash -and $data.modLockSha256) { return [string]$data.modLockSha256 -ieq $ModLockHash }
    return $true
}

function Find-CegaVerifiedRelease([string]$ApplicationHome, [string]$Version, [string]$Repository) {
    $releaseRoot = Get-CegaChildPath $ApplicationHome '.cega/releases'
    if (!(Test-Path -LiteralPath $releaseRoot -PathType Container)) { return $null }
    foreach ($dir in @(Get-ChildItem -LiteralPath $releaseRoot -Force -Directory | Sort-Object LastWriteTimeUtc -Descending)) {
        if ($dir.Name -notmatch '^[A-Za-z0-9.-]+$' -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { continue }
        try {
            $info = Get-CegaVersion $dir.FullName
            if ([string]$info.version -ne $Version -or [string]$info.repository -cne $Repository) { continue }
            Test-CegaReleaseFiles $dir.FullName $Version $Repository | Out-Null
            return $dir
        } catch { continue }
    }
    return $null
}

function Write-CegaActivation([string]$ApplicationHome, [string]$Version, [string]$Relative, [string]$ModLockHash) {
    if ($Relative -notmatch '^\.cega/releases/[A-Za-z0-9.-]+$') { throw 'Invalid active release pointer.' }
    $stateRoot = Get-CegaChildPath $ApplicationHome '.cega'
    New-Item -ItemType Directory -Path $stateRoot -Force | Out-Null
    Write-CegaJson (Join-Path $stateRoot 'active.json') ([ordered]@{
        schemaVersion = 1
        version = $Version
        relativePath = $Relative
        installId = (Get-CegaInstallId $Version $ModLockHash)
        activatedAtUtc = [DateTime]::UtcNow.ToString('o')
    })
}

function Receive-CegaRelease([string]$ApplicationHome, $Latest, [string]$Repository) {
    $work = Get-CegaChildPath $ApplicationHome ('.cega/download-' + [guid]::NewGuid().ToString('N'))
    $next = $null
    $relative = $null
    $verified = $false
    try {
        New-Item -ItemType Directory -Path $work | Out-Null
        $zip = Join-Path $work 'CegaCompany.zip'
        $checksum = $zip + '.sha256'
        Get-CegaDownload $Latest.ZipUrl $zip
        Get-CegaDownload $Latest.HashUrl $checksum
        Test-CegaArchiveHash $zip $checksum $Latest.Digest
        $relative = '.cega/releases/' + $Latest.Version + '-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
        $next = Get-CegaChildPath $ApplicationHome $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $next) -Force | Out-Null
        Expand-CegaRelease $zip $next
        Test-CegaReleaseFiles $next $Latest.Version $Repository | Out-Null
        $verified = $true
        return [pscustomobject]@{ Root = $next; Relative = $relative }
    } finally {
        foreach ($path in @($work, $(if (-not $verified) { $next }))) {
            if ($path -and (Test-Path -LiteralPath $path)) {
                try { Remove-Item -LiteralPath $path -Recurse -Force -ErrorAction Stop }
                catch { Write-Warning ('Could not remove update work files: ' + $_.Exception.Message) }
            }
        }
    }
}

function Install-CegaUpdate([string]$ApplicationHome, [string]$CurrentRoot) {
    $config = Get-CegaVersion $CurrentRoot
    $latest = Get-CegaLatestRelease $config
    if ([version]$latest.Version -le [version]$config.version) {
        Sync-CegaPublicDocuments $ApplicationHome $CurrentRoot
        Write-Host "Установщик уже актуален: $($config.version)."
        return $null
    }
    $stored = Find-CegaVerifiedRelease $ApplicationHome $latest.Version $config.repository
    if ($stored) {
        $relative = '.cega/releases/' + $stored.Name
        $next = Get-CegaChildPath $ApplicationHome $relative
        Write-Host "Сборка $($latest.Version) уже проверена, повторная загрузка не нужна." -ForegroundColor Cyan
    } else {
        Write-Host "GitHub: $($config.version) -> $($latest.Version). Скачивание и проверка..." -ForegroundColor Cyan
        $received = Receive-CegaRelease $ApplicationHome $latest $config.repository
        $next = $received.Root
        $relative = $received.Relative
    }
    $lock = Get-CegaReleaseLockHash $next
    Sync-CegaPublicDocuments $ApplicationHome $next
    Write-CegaActivation $ApplicationHome $latest.Version $relative $lock
    Set-CegaReleaseVisibility $ApplicationHome
    Write-Host "ГОТОВО: файлы сборки обновлены до $($latest.Version). Для установки модов выбери пункт 2." -ForegroundColor Green
    return $next
}

function Get-CegaReleaseLayout([string]$Root) {
    $payload = Get-CegaPayloadRoot $Root
    if ($payload -ine $Root -and (Test-Path -LiteralPath (Join-Path $Root 'app/release-manifest.json') -PathType Leaf)) {
        return [pscustomobject]@{ Root = $Root; Manifest = 'app/release-manifest.json' }
    }
    if (Test-Path -LiteralPath (Join-Path $payload 'release-manifest.json') -PathType Leaf) {
        return [pscustomobject]@{ Root = $payload; Manifest = 'release-manifest.json' }
    }
    return $null
}

function Test-CegaListedFiles([string]$Root) {
    $layout = Get-CegaReleaseLayout $Root
    if (!$layout) { return [pscustomobject]@{ Ok = $false; Checked = 0; Problems = @('Манифест релиза не найден.') } }
    $version = Get-CegaVersion $layout.Root
    $manifest = Get-Content -LiteralPath (Join-Path $layout.Root $layout.Manifest) -Raw -Encoding UTF8 | ConvertFrom-Json
    $problems = New-Object System.Collections.Generic.List[string]
    if ($manifest.product -ne 'Cega Company' -or $manifest.schemaVersion -ne 1 -or $manifest.version -ne $version.version) {
        $problems.Add('Манифест не совпадает с version.json.')
    }
    $checked = 0
    foreach ($entry in @($manifest.files)) {
        $checked++
        if ($entry.path -notmatch '\S' -or $entry.sha256 -notmatch '^[A-Fa-f0-9]{64}$') { $problems.Add('Повреждена запись манифеста.'); continue }
        try { $path = Get-CegaChildPath $layout.Root $entry.path }
        catch { $problems.Add($_.Exception.Message); continue }
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { $problems.Add('Нет файла: ' + $entry.path); continue }
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $entry.sha256) { $problems.Add('Изменён файл: ' + $entry.path) }
    }
    return [pscustomobject]@{ Ok = ($problems.Count -eq 0); Checked = $checked; Problems = @($problems) }
}

function Test-CegaGameFiles([string]$Game) {
    $problems = New-Object System.Collections.Generic.List[string]
    if (!$Game) { $problems.Add('Папка игры не найдена.'); return [pscustomobject]@{ Ok = $false; Problems = @($problems) } }
    foreach ($relative in @('Lethal Company.exe', 'BepInEx/core/BepInEx.Preloader.dll', 'winhttp.dll', 'doorstop_config.ini', 'CegaCompany-install.json')) {
        if (!(Test-Path -LiteralPath (Join-Path $Game ($relative.Replace('/','\'))) -PathType Leaf)) { $problems.Add('Нет файла: ' + $relative) }
    }
    $receiptPath = Join-Path $Game 'CegaCompany-install.json'
    $lockPath = Join-Path $Game 'MODS-LOCK.txt'
    if ((Test-Path -LiteralPath $receiptPath -PathType Leaf) -and (Test-Path -LiteralPath $lockPath -PathType Leaf)) {
        try {
            $receipt = Get-Content -LiteralPath $receiptPath -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($receipt.modLockSha256 -and $receipt.modLockSha256 -notmatch '^[A-Fa-f0-9]{64}$') { $problems.Add('В квитанции повреждена контрольная сумма списка модов.') }
            elseif ($receipt.modLockSha256 -and (Get-FileHash -LiteralPath $lockPath -Algorithm SHA256).Hash -ine $receipt.modLockSha256) {
                $problems.Add('Список модов в игре не совпадает с квитанцией установки.')
            }
        } catch { $problems.Add('Квитанция установки не читается.') }
    }
    return [pscustomobject]@{ Ok = ($problems.Count -eq 0); Problems = @($problems) }
}

function Show-CegaIntegrity([string]$ApplicationHome, [string]$CurrentRoot, [string]$Game) {
    $installer = Test-CegaListedFiles $CurrentRoot
    $installedGame = Test-CegaGameFiles $Game
    Write-Host ''
    Write-Host '===== ЦЕЛОСТНОСТЬ =====' -ForegroundColor Cyan
    if ($installer.Ok) { Write-Host "Установщик: совпадает с манифестом ($($installer.Checked) файлов)." -ForegroundColor Green }
    else {
        Write-Host 'Установщик: есть расхождения.' -ForegroundColor Yellow
        foreach ($problem in @($installer.Problems | Select-Object -First 15)) { Write-Host (' - ' + $problem) }
    }
    if ($installedGame.Ok) { Write-Host 'Игра: загрузчик и квитанция на месте.' -ForegroundColor Green }
    else {
        Write-Host 'Игра: проверка не пройдена.' -ForegroundColor Yellow
        foreach ($problem in @($installedGame.Problems | Select-Object -First 15)) { Write-Host (' - ' + $problem) }
    }
    return [bool]($installer.Ok -and $installedGame.Ok)
}

function Get-CegaRollbackRelease([string]$ApplicationHome, [string]$CurrentRoot) {
    $current = Get-CegaVersion $CurrentRoot
    $currentFull = [IO.Path]::GetFullPath((Get-CegaPayloadRoot $CurrentRoot)).TrimEnd('\')
    $candidates = @()
    $releaseRoot = Get-CegaChildPath $ApplicationHome '.cega/releases'
    if (Test-Path -LiteralPath $releaseRoot -PathType Container) {
        foreach ($dir in @(Get-ChildItem -LiteralPath $releaseRoot -Force -Directory)) {
            if ($dir.Name -notmatch '^[A-Za-z0-9.-]+$' -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { continue }
            $payload = [IO.Path]::GetFullPath((Get-CegaPayloadRoot $dir.FullName)).TrimEnd('\')
            if ($payload -ieq $currentFull) { continue }
            try { $info = Get-CegaVersion $dir.FullName } catch { continue }
            $candidates += [pscustomobject]@{ ReleaseRoot = $dir.FullName; VersionText = [string]$info.version; Relative = ('.cega/releases/' + $dir.Name); When = $dir.LastWriteTimeUtc }
        }
    }
    $original = [IO.Path]::GetFullPath((Get-CegaPayloadRoot $ApplicationHome)).TrimEnd('\')
    if ($original -ine $currentFull -and (Test-Path -LiteralPath (Join-Path $original 'version.json') -PathType Leaf)) {
        try {
            $info = Get-CegaVersion $original
            $releaseRoot = Get-CegaPublicHome $ApplicationHome
            $candidates += [pscustomobject]@{ ReleaseRoot = $releaseRoot; VersionText = [string]$info.version; Relative = $null; When = (Get-Item -LiteralPath $original).LastWriteTimeUtc }
        } catch { }
    }
    $currentVersion = [version]$current.version
    $chosen = @($candidates | Where-Object { ([version]$_.VersionText) -lt $currentVersion } | Sort-Object @{ Expression = { [version]$_.VersionText }; Descending = $true }, @{ Expression = 'When'; Descending = $true })
    if ($chosen.Count -lt 1) { return $null }
    return $chosen[0]
}

function Restore-CegaRelease([string]$ApplicationHome, [string]$CurrentRoot, [string]$Game, $Candidate, [string]$ReadyText) {
    Assert-GameClosed $Game
    if (!$Candidate) { $Candidate = Get-CegaRollbackRelease $ApplicationHome $CurrentRoot }
    if (!$Candidate) { throw 'Предыдущей сборки рядом с установщиком нет.' }
    $cache = Get-CegaChildPath $ApplicationHome 'package-cache'
    New-Item -ItemType Directory -Path $cache -Force | Out-Null
    Invoke-CegaReleaseInstall $Candidate.ReleaseRoot $Game $cache
    $stateRoot = Get-CegaChildPath $ApplicationHome '.cega'
    $active = Join-Path $stateRoot 'active.json'
    if ($Candidate.Relative) {
        Write-CegaActivation $ApplicationHome ([string]$Candidate.VersionText) ([string]$Candidate.Relative) (Get-CegaReleaseLockHash $Candidate.ReleaseRoot)
    } elseif (Test-Path -LiteralPath $active -PathType Leaf) {
        Remove-Item -LiteralPath $active -Force
    }
    try { Sync-CegaPublicDocuments $ApplicationHome $Candidate.ReleaseRoot }
    catch { Write-Warning ('Откат выполнен, но видимые документы не обновлены: ' + $_.Exception.Message) }
    Set-CegaReleaseVisibility $ApplicationHome
    if ([string]::IsNullOrWhiteSpace($ReadyText)) { $ReadyText = 'ГОТОВО: откат на Cega Company ' + $Candidate.VersionText + '.' }
    Write-Host $ReadyText -ForegroundColor Green
    return [string]$Candidate.ReleaseRoot
}

function Clear-CegaDirectory([string]$Path) {
    if (!(Test-Path -LiteralPath $Path)) { return $false }
    $item = Get-Item -LiteralPath $Path -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw ('Refusing to clear a link: ' + $item.FullName) }
    if (!$item.PSIsContainer) { throw ('Cache path is a file: ' + $item.FullName) }
    foreach ($child in @(Get-ChildItem -LiteralPath $item.FullName -Force)) {
        if ($child.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw ('Refusing to delete a link: ' + $child.FullName) }
        Remove-Item -LiteralPath $child.FullName -Recurse -Force -ErrorAction Stop
    }
    return $true
}

function Clear-CegaCache([string]$ApplicationHome, [string]$Game) {
    $cleared = New-Object System.Collections.Generic.List[string]
    $cache = Get-CegaChildPath $ApplicationHome 'package-cache'
    if (Clear-CegaDirectory $cache) { $cleared.Add($cache) }
    $state = Get-CegaChildPath $ApplicationHome '.cega'
    if (Test-Path -LiteralPath $state -PathType Container) {
        foreach ($download in @(Get-ChildItem -LiteralPath $state -Force -Directory | Where-Object { $_.Name -like 'download-*' })) {
            if ($download.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw ('Refusing to delete a link: ' + $download.FullName) }
            Assert-DirectChild $download.FullName $state
            Remove-Item -LiteralPath $download.FullName -Recurse -Force -ErrorAction Stop
            $cleared.Add($download.FullName)
        }
    }
    if ($Game) {
        Assert-GameClosed $Game
        foreach ($relative in @('Cache', 'BepInEx\cache')) {
            $target = Join-Path $Game $relative
            if (Clear-CegaDirectory $target) { $cleared.Add($target) }
        }
    }
    if ($cleared.Count -eq 0) { Write-Host 'Кеш уже пуст.' }
    else {
        Write-Host 'Очищено:' -ForegroundColor Green
        foreach ($path in $cleared) { Write-Host (' - ' + $path) }
        Write-Host 'Следующая установка заново скачает недостающие пакеты.'
    }
    return @($cleared)
}

function Write-CegaDiagnostics([string]$ApplicationHome, [string]$CurrentRoot, [string]$Game, [string]$GitHubStatus) {
    $config = Get-CegaVersion $CurrentRoot
    $installer = Test-CegaListedFiles $CurrentRoot
    $installedGame = Test-CegaGameFiles $Game
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('CEGA COMPANY diagnostics')
    $lines.Add('Installer: ' + $config.version)
    $lines.Add('Active payload: ' + [IO.Path]::GetFullPath((Get-CegaPayloadRoot $CurrentRoot)))
    $lines.Add('Installed: ' + (Get-CegaInstalledVersion $Game))
    $lines.Add('GitHub: ' + $GitHubStatus)
    $lines.Add('Game: ' + $(if ($Game) { $Game } else { 'not found' }))
    $lines.Add('Game running: ' + [bool](Get-Process -Name 'Lethal Company' -ErrorAction SilentlyContinue))
    $lines.Add('Installer manifest: ' + $(if ($installer.Ok) { 'ok (' + $installer.Checked + ' files)' } else { ($installer.Problems -join '; ') }))
    $lines.Add('Game files: ' + $(if ($installedGame.Ok) { 'ok' } else { ($installedGame.Problems -join '; ') }))
    $cache = Get-CegaChildPath $ApplicationHome 'package-cache'
    $cacheBytes = 0L
    $cacheFiles = 0
    if (Test-Path -LiteralPath $cache -PathType Container) {
        $files = @(Get-ChildItem -LiteralPath $cache -Recurse -Force -File -ErrorAction SilentlyContinue)
        $cacheFiles = $files.Count
        $cacheBytes = [long](($files | Measure-Object Length -Sum).Sum)
    }
    $lines.Add('Package cache: ' + $cacheFiles + ' files, ' + [math]::Round($cacheBytes / 1MB, 1) + ' MB')
    if ($Game) {
        $backupRoot = Join-Path (Split-Path -Parent $Game) 'LethalCompany-ModBackups'
        $backupCount = if (Test-Path -LiteralPath $backupRoot -PathType Container) { @(Get-ChildItem -LiteralPath $backupRoot -Force -Directory).Count } else { 0 }
        $lines.Add('Game backups: ' + $backupCount)
        foreach ($log in @(
            (Join-Path $Game 'BepInEx\LogOutput.log'),
            (Join-Path $env:USERPROFILE 'AppData\LocalLow\ZeekerssRBLX\Lethal Company\Player.log')
        )) {
            if (!(Test-Path -LiteralPath $log -PathType Leaf)) { $lines.Add('Log missing: ' + $log); continue }
            $info = Get-Item -LiteralPath $log
            $errors = 0
            $stream = [IO.File]::Open($log, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
            try {
                $take = [Math]::Min(262144L, $stream.Length)
                if ($take -gt 0) {
                    $stream.Seek(-$take, [IO.SeekOrigin]::End) | Out-Null
                    $buffer = New-Object byte[] $take
                    $read = $stream.Read($buffer, 0, $buffer.Length)
                    $text = [Text.Encoding]::UTF8.GetString($buffer, 0, $read)
                    $errors = ([regex]::Matches($text, '(?i)\[Error|Exception')).Count
                }
            } finally { $stream.Dispose() }
            $lines.Add('Log: ' + $log + ' | ' + [math]::Round($info.Length / 1KB, 1) + ' KB | tail errors ' + $errors)
        }
    }
    $state = Get-CegaChildPath $ApplicationHome '.cega'
    New-Item -ItemType Directory -Path $state -Force | Out-Null
    $report = Join-Path $state ('diagnostics-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.txt')
    [IO.File]::WriteAllLines($report, $lines, [Text.UTF8Encoding]::new($false))
    $old = @(Get-ChildItem -LiteralPath $state -Force -File -Filter 'diagnostics-*.txt' | Sort-Object LastWriteTime -Descending | Select-Object -Skip 2)
    foreach ($file in $old) { Remove-Item -LiteralPath $file.FullName -Force }
    Write-Host ''
    Write-Host '===== ДИАГНОСТИКА =====' -ForegroundColor Cyan
    foreach ($line in $lines) { Write-Host $line }
    Write-Host ('Отчёт: ' + $report)
    return $report
}
