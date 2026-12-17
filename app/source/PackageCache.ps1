function Get-CegaPackageCacheKey([string[]]$PackageIds) {
    [string[]]$ordered = $PackageIds.Clone()
    [Array]::Sort($ordered,[StringComparer]::Ordinal)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes(($ordered -join "`n"))
        return [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-','').ToLowerInvariant()
    } finally { $sha.Dispose() }
}

function Get-CegaDownloadPackageIds([string[]]$LockedPackages) {
    $LockedPackages | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -notlike 'Y4NGZ313-Y4NGZContent-*' }
}

function Get-CegaPackageCacheBases {
    'https://46.62.160.46/api/v1/package-cache'
    'https://cega-company.glladn.xyz/api/v1/package-cache'
}

function Show-CegaPackageCacheStatus([string]$ReleaseRoot) {
    try {
        if ($ReleaseRoot) {
            $payload = Get-CegaPayloadRoot $ReleaseRoot
            $version = (Get-CegaVersion $payload).version
            $ids = @(Get-CegaDownloadPackageIds (Get-Content -LiteralPath (Join-Path $payload 'MODS-LOCK.txt') -ErrorAction Stop))
            if (!$ids.Count) { throw 'Empty package list.' }
            $key = Get-CegaPackageCacheKey $ids
            $statusPath = "$key/status"
        } else {
            $statusPath = 'latest/status'
        }
        $result = $null
        foreach ($base in (Get-CegaPackageCacheBases)) {
            try {
                $result = Invoke-RestMethod -UseBasicParsing -Uri "$base/$statusPath" -TimeoutSec 12 -MaximumRedirection 0 -ErrorAction Stop
                if ($result.state -cin @('current','missing','mismatch')) { break }
            } catch { }
        }
        if (!$ReleaseRoot) {
            if ($result.version -notmatch '^\d+\.\d+$') { throw 'Invalid release version.' }
            $version = $result.version
        }
        switch -CaseSensitive ($result.state) {
            'current' { Write-Host "Кеш CEGA API актуален для релиза $version. Список пакетов в ZIP совпадает." -ForegroundColor Green }
            { $_ -cin @('missing','mismatch') } {
                Write-Host "Кеш CEGA API устарел для релиза $version. Нужен актуальный архив пакетов." -ForegroundColor Yellow
            }
            default { throw 'Unknown cache status.' }
        }
    } catch {
        Write-Host 'Кеш CEGA API: актуальность проверить не удалось.' -ForegroundColor Yellow
    }
}

function Expand-CegaPackageCache([string]$Zip, [string]$Cache, [string[]]$PackageIds) {
    $expected = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($id in $PackageIds) {
        if ($id -cnotmatch '^[A-Za-z0-9_]+-[A-Za-z0-9_]+-\d+\.\d+\.\d+$' -or !$expected.Add("package-cache/$id.zip")) {
            throw 'Некорректная запись в списке пакетов.'
        }
    }
    $archive = [IO.Compression.ZipFile]::OpenRead($Zip)
    try {
        foreach ($entry in $archive.Entries) {
            if (!$expected.Remove($entry.FullName) -or $entry.Length -le 0 -or $entry.Length -gt 2GB) {
                throw 'Архив API CEGA содержит неожиданный пакет.'
            }
        }
        if ($expected.Count) { throw 'В архиве API CEGA отсутствуют пакеты этой сборки.' }
        foreach ($entry in $archive.Entries) {
            $target = Get-CegaChildPath $Cache $entry.Name
            $temporary = Get-CegaChildPath $Cache ($entry.Name + '.cega-import')
            try {
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$temporary,$true)
                if ([IO.File]::Exists($target)) { [IO.File]::Replace($temporary,$target,[NullString]::Value) }
                else { [IO.File]::Move($temporary,$target) }
            } finally {
                if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
            }
        }
    } finally { $archive.Dispose() }
}

function Receive-CegaPackageArchive([string]$Curl, [string]$Url, [string]$Password, [string]$Partial) {
    $retryDelay = @(2, 5, 10)
    for ($attempt = 0; $attempt -le $retryDelay.Count; $attempt++) {
        ('header = "Authorization: Bearer ' + $Password + '"') |
            & $Curl --config - --fail --show-error --progress-bar --proto '=https' --header 'Accept-Encoding: identity' --header 'Cache-Control: no-cache' --connect-timeout 25 --speed-limit 1024 --speed-time 90 --continue-at - --output $Partial $Url
        $code = $LASTEXITCODE
        if ($code -eq 0) { return }
        if ($code -in 33,36) {
            [IO.File]::Delete($Partial)
            throw 'API CEGA отклонил диапазон. При следующей установке архив скачается заново.'
        }
        if ($attempt -ge $retryDelay.Count -or $code -notin 5,6,7,18,28,52,55,56,92) {
            throw "Скачивание с API CEGA прервано (curl $code). Повторная установка через CEGA API продолжит загрузку."
        }
        $delay = $retryDelay[$attempt]
        Write-Host "Соединение прервалось (curl $code). Повтор через $delay сек. с сохранённого места."
        Start-Sleep -Seconds $delay
    }
}

function Import-CegaPackageCache([string]$Cache, [string[]]$PackageIds) {
    $missing = @($PackageIds | Where-Object { !(Test-Path -LiteralPath (Get-CegaChildPath $Cache ($_+'.zip')) -PathType Leaf) })
    if (!$missing.Count) {
        Write-Host 'Все пакеты уже есть в локальном кеше.'
        return
    }
    $key = Get-CegaPackageCacheKey $PackageIds
    $password = $env:CEGA_CACHE_DOWNLOAD_PASSWORD
    if (!$password) {
        $secret = Read-Host 'Пароль для скачивания с API CEGA' -AsSecureString
        $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secret)
        try { $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
        finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secret.Dispose() }
    }
    if ($password -cnotmatch '^[a-f0-9]{64}$') { throw 'Нужен пароль из 64 символов (0–9, a–f).' }
    $partial = Get-CegaChildPath $Cache ("cega-$key.zip.download")
    $expectedHash = $null
    $lastFailure = $null
    $verified = $false
    foreach ($base in (Get-CegaPackageCacheBases)) {
        if ($lastFailure) { Write-Host 'Проверяю резервный адрес CEGA API…' }
        $url = "$base/$key/package-cache.zip"
        try {
            $checksum = (Invoke-WebRequest -UseBasicParsing -Uri ($url+'.sha256') -Headers @{Authorization="Bearer $password"} -TimeoutSec 20 -MaximumRedirection 0 -ErrorAction Stop).Content
            if ($checksum -is [byte[]]) { $checksum = [Text.Encoding]::ASCII.GetString($checksum) }
            if ($checksum.Trim() -notmatch '^([a-fA-F0-9]{64})\s+\*?package-cache\.zip$') {
                throw 'API CEGA вернул неверную контрольную сумму.'
            }
            $sha = $Matches[1]
            if ($expectedHash -and $sha -ine $expectedHash) { throw 'Адреса CEGA API вернули разные контрольные суммы.' }
            $expectedHash = $sha
            if (!(Test-Path -LiteralPath $partial -PathType Leaf) -or (Get-FileHash -LiteralPath $partial).Hash -ine $sha) {
                $curl = Get-Command curl.exe -CommandType Application -ErrorAction SilentlyContinue
                if (!$curl) { throw 'Для скачивания большого архива нужен curl.exe из Windows.' }
                Write-Host "Скачивание кеша CEGA API ($($PackageIds.Count) пакетов, $($missing.Count) отсутствуют)…"
                Receive-CegaPackageArchive $curl.Source $url $password $partial
                if ((Get-FileHash -LiteralPath $partial).Hash -ine $sha) {
                    [IO.File]::Delete($partial)
                    throw 'SHA-256 скачанного архива API CEGA не совпал.'
                }
            }
            $verified = $true
            break
        } catch {
            $lastFailure = $_
        }
    }
    if (!$verified) { throw $lastFailure }
    Write-Host 'SHA-256 совпал. Распаковываю пакеты в локальный кеш…'
    Expand-CegaPackageCache $partial $Cache $PackageIds
    [IO.File]::Delete($partial)
}
