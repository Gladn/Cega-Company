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

function Show-CegaPackageCacheStatus([string]$ReleaseRoot) {
    try {
        $base = 'https://cega-company.glladn.xyz/api/v1/package-cache'
        if ($ReleaseRoot) {
            $payload = Get-CegaPayloadRoot $ReleaseRoot
            $version = (Get-CegaVersion $payload).version
            $ids = @(Get-CegaDownloadPackageIds (Get-Content -LiteralPath (Join-Path $payload 'MODS-LOCK.txt') -ErrorAction Stop))
            if (!$ids.Count) { throw 'Empty package list.' }
            $key = Get-CegaPackageCacheKey $ids
            $uri = "$base/$key/status"
        } else {
            $uri = "$base/latest/status"
        }
        $result = Invoke-RestMethod -UseBasicParsing -Uri $uri -TimeoutSec 12 -MaximumRedirection 0 -ErrorAction Stop
        if ($result.lockHash -cnotmatch '^[a-f0-9]{64}$' -or ($ReleaseRoot -and $result.lockHash -cne $key)) { throw 'Invalid cache status response.' }
        if (!$ReleaseRoot) {
            if ($result.version -notmatch '^\d+\.\d+$') { throw 'Invalid release version.' }
            $version = $result.version
        }
        switch -CaseSensitive ($result.state) {
            'current' { Write-Host "Кеш CEGA API актуален для релиза $version. Список пакетов в ZIP совпадает." -ForegroundColor Green }
            'missing' {
                Write-Host "Кеш CEGA API неактуален для релиза $version. Нужен ZIP с его набором пакетов." -ForegroundColor Yellow
                Write-Host "Ключ пакетов для загрузки: $($result.lockHash)"
            }
            'mismatch' {
                Write-Host "Кеш CEGA API для $version не прошёл сверку. Проверь ZIP и его файл SHA-256 на сервере." -ForegroundColor Yellow
                Write-Host "Ключ архива для замены: $($result.lockHash)"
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

function Import-CegaPackageCache([string]$Cache, [string[]]$PackageIds) {
    $missing = @($PackageIds | Where-Object { !(Test-Path -LiteralPath (Get-CegaChildPath $Cache ($_+'.zip')) -PathType Leaf) })
    if (!$missing.Count) {
        Write-Host 'Все пакеты уже есть в локальном кеше.'
        return
    }
    $key = Get-CegaPackageCacheKey $PackageIds
    $url = "https://cega-company.glladn.xyz/api/v1/package-cache/$key/package-cache.zip"
    $password = $env:CEGA_CACHE_DOWNLOAD_PASSWORD
    if (!$password) {
        $secret = Read-Host 'Пароль для скачивания с API CEGA' -AsSecureString
        $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secret)
        try { $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
        finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secret.Dispose() }
    }
    if ($password -cnotmatch '^[a-f0-9]{64}$') { throw 'Нужен пароль из 64 символов (0–9, a–f).' }
    try {
        $checksum = (Invoke-WebRequest -UseBasicParsing -Uri ($url+'.sha256') -Headers @{Authorization="Bearer $password"} -TimeoutSec 20 -MaximumRedirection 0).Content
    } catch {
        throw ('API CEGA не выдал контрольную сумму для этой сборки: ' + $_.Exception.Message)
    }
    if ($checksum -is [byte[]]) { $checksum = [Text.Encoding]::ASCII.GetString($checksum) }
    if ($checksum.Trim() -notmatch '^([a-fA-F0-9]{64})\s+\*?package-cache\.zip$') {
        throw 'API CEGA вернул неверную контрольную сумму.'
    }
    $sha = $Matches[1]
    $partial = Get-CegaChildPath $Cache ("cega-$key.zip.download")
    $verified = (Test-Path -LiteralPath $partial -PathType Leaf) -and (Get-FileHash -LiteralPath $partial).Hash -ieq $sha
    if (!$verified) {
        $curl = Get-Command curl.exe -CommandType Application -ErrorAction SilentlyContinue
        if (!$curl) { throw 'Для скачивания большого архива нужен curl.exe из Windows.' }
        Write-Host "Скачивание архива пакетов с API CEGA ($($PackageIds.Count) пакетов, $($missing.Count) отсутствуют)…"
        ('header = "Authorization: Bearer ' + $password + '"') | & $curl.Source --config - --fail --show-error --progress-bar --proto '=https' --header 'Accept-Encoding: identity' --header 'Cache-Control: no-cache' --connect-timeout 15 --speed-limit 1024 --speed-time 60 --continue-at - --output $partial $url
        if ($LASTEXITCODE -eq 33 -or $LASTEXITCODE -eq 36) {
            [IO.File]::Delete($partial)
            throw 'API CEGA не смог продолжить скачивание. Выбери CEGA API ещё раз.'
        }
        if ($LASTEXITCODE -ne 0) { throw "Скачивание с API CEGA прервано (curl $LASTEXITCODE). Повторная установка через CEGA API продолжит загрузку." }
        if ((Get-FileHash -LiteralPath $partial).Hash -ine $sha) {
            [IO.File]::Delete($partial)
            throw 'SHA-256 скачанного архива API CEGA не совпал.'
        }
    }
    Write-Host 'SHA-256 совпал. Распаковываю пакеты в локальный кеш…'
    Expand-CegaPackageCache $partial $Cache $PackageIds
    [IO.File]::Delete($partial)
}
