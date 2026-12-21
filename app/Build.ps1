param([Parameter(Position=0)][string]$GamePath, [switch]$SelfTestOnly, [switch]$FindGameOnly, [switch]$BuildOnly, [string]$CachePath, [string]$DownloadCache, [switch]$UseCegaPackageCache)
$ErrorActionPreference = 'Stop'
Write-Host '=== CEGA COMPANY ===' -ForegroundColor Cyan
Write-Host "Script: $PSCommandPath"
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression.FileSystem
$base = $PSScriptRoot
. (Join-Path $base 'AutoInstall.ps1')
. (Join-Path $base 'Validation.ps1')
. (Join-Path $base 'Presets.ps1')
. (Join-Path $base 'Compatibility.ps1')
. (Join-Path $base 'source/Repair-ManuLogger.ps1')
. (Join-Path $base 'source/Repair-TextGetter.ps1')
. (Join-Path $base 'source/Repair-OpenLib.ps1')
. (Join-Path $base 'source/PackageCache.ps1')
if (Test-Path -LiteralPath (Join-Path $base 'Lethal Company.exe')) { Write-Host 'Run this builder outside the game directory.' -ForegroundColor Red; exit 1 }
$cache = if ($DownloadCache) { [IO.Path]::GetFullPath($DownloadCache) } else { Join-Path $base 'package-cache' }
$readCaches = @()
if ($CachePath) { $readCaches += (Resolve-Path -LiteralPath $CachePath -ErrorAction Stop).ProviderPath }
foreach ($oldVersion in @('v19','v18','v17','v16','v15','v14','v13','v12','v11','v10','v9','v8','v7','v6','v5','v4')) {
    $readCaches += Join-Path (Split-Path -Parent $base) ("LethalCompany_ModPack_Builder_$oldVersion\package-cache")
    $readCaches += Join-Path $env:USERPROFILE ("Downloads\LethalCompany_ModPack_Builder_$oldVersion\package-cache")
    foreach ($drive in @(Get-PSDrive -PSProvider FileSystem)) {
        $readCaches += Join-Path $drive.Root ("Downloads\LethalCompany_ModPack_Builder_$oldVersion\package-cache")
    }
}
$readCaches = @($readCaches | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -Unique)
$selected = @{}
$script:configConflicts = New-Object 'System.Collections.Generic.List[string]'
$script:currentPackage = ''
$script:gameRoot = ''
$script:configOwners = @{}
$queue = New-Object 'System.Collections.Generic.Queue[string]'
$roots = @(Get-Content -LiteralPath (Join-Path $base 'mods.txt') | Where-Object { $_.Trim() })
function Add-Package([string]$id) {
    $id = Resolve-CegaPackage $id
    if ($id -notmatch '^([A-Za-z0-9_]+)-([A-Za-z0-9_]+)-(\d+\.\d+\.\d+)$') { throw "Invalid package: $id" }
    $key = $Matches[1] + '-' + $Matches[2]
    $ver = [version]$Matches[3]
    if (!$selected.ContainsKey($key) -or [version]($selected[$key].Split('-')[-1]) -lt $ver) {
        $selected[$key] = $id
        $queue.Enqueue($id)
    }
}
$script:validatedPackages = @{}
$script:extractedPackages = @{}
$script:downloadEngine = 'PowerShell'
$script:installLock = $null
function Get-Package([string]$id) {
    if ($id -like 'Y4NGZ313-Y4NGZContent-*') {
        # The original content archive is ~1 GB. Distribute its verified 1.3 MB
        # voice-only subset so installing a fix does not download unused media.
        if ($id -ne 'Y4NGZ313-Y4NGZContent-1.1.1') { throw 'Update the pinned voice subset before changing Y4NGZContent.' }
        $subset=Join-Path $base 'extras/content/Y4NGZContent'
        if ((Get-FileHash -LiteralPath (Join-Path $subset 'y4ngz-stranger-voice.bundle')).Hash -ne '89404C23978DB35FDC9B6A8E16CA8E1A957BC0EA1C7FB8BC9FE242A2F649434F') { throw 'Bundled Stranger voice content failed its checksum.' }
        return $subset
    }
    if ($script:validatedPackages.ContainsKey($id)) {
        $chosen = [string]$script:validatedPackages[$id]
        if (!(Test-Path -LiteralPath $chosen -PathType Leaf)) { throw "Validated package is missing: $id" }
        Write-Host "Using validated $id"
        return $chosen
    }
    if ($script:downloadEngine -eq 'C#') { throw "C# did not return a validated path for $id" }
    New-Item -ItemType Directory -Force -Path $cache | Out-Null
    $file = Join-Path $cache ($id + '.zip')
    if (!(Test-Path -LiteralPath $file)) {
        if ($UseCegaPackageCache) { throw "В кеше API CEGA отсутствует пакет $id." }
        foreach ($readCache in $readCaches) {
            $existing = Join-Path $readCache ($id + '.zip')
            if (Test-Path -LiteralPath $existing -PathType Leaf) { Write-Host "Using cached $id"; return $existing }
        }
        $p = $id.Split('-')
        $url = 'https://thunderstore.io/package/download/{0}/{1}/{2}/' -f $p[0],$p[1],$p[2]
        Write-Host "Downloading $id"
        $temp = $file + '.part'
        for ($attempt = 1; $attempt -le 3; $attempt++) {
            try {
                Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $temp -TimeoutSec 1800
                $check = [IO.Compression.ZipFile]::OpenRead($temp)
                try { if (!$check.GetEntry('manifest.json')) { throw "Missing manifest: $id" } } finally { $check.Dispose() }
                Move-Item -LiteralPath $temp -Destination $file -Force
                break
            } catch {
                if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
                if ($attempt -eq 3) { throw }
                Start-Sleep -Seconds (2 * $attempt)
            }
        }
    }
    else { Write-Host "Using cached $id" }
    return $file
}
function Read-Manifest([string]$file) {
    if (Test-Path -LiteralPath $file -PathType Container) {
        return (Get-Content -LiteralPath (Join-Path $file 'manifest.json') -Raw | ConvertFrom-Json)
    }
    $zip = [IO.Compression.ZipFile]::OpenRead($file)
    try {
        $entry = $zip.GetEntry('manifest.json')
        if (!$entry) { throw "Missing manifest: $file" }
        $reader = New-Object IO.StreamReader($entry.Open())
        try { return ($reader.ReadToEnd() | ConvertFrom-Json) } finally { $reader.Dispose() }
    } finally { $zip.Dispose() }
}
function Copy-Tree([string]$source,[string]$dest) {
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    Get-ChildItem -LiteralPath $source -Force | ForEach-Object {
        $target = Join-Path $dest $_.Name
        if ($_.PSIsContainer) { Copy-Tree $_.FullName $target }
        else {
            if (Test-Path -LiteralPath $target) {
                if ((Get-FileHash -LiteralPath $_.FullName).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
                    $configRoot = [IO.Path]::GetFullPath((Join-Path (Join-Path $script:gameRoot 'BepInEx') 'config')).TrimEnd([char[]]@('\','/')) + [IO.Path]::DirectorySeparatorChar
                    $fullTarget = [IO.Path]::GetFullPath($target)
                    $isConfig = $fullTarget.StartsWith($configRoot, [StringComparison]::OrdinalIgnoreCase) -and [IO.Path]::GetExtension($fullTarget) -ieq '.cfg'
                    if ($isConfig) {
                        $relative = $fullTarget.Substring($configRoot.Length)
                        $owner = $script:configOwners[$target]
                        if (!$owner) { $owner = 'unknown' }
                        # For this specific config, prefer the package owning the fix over the base pack.
                        $preferIncoming = ($relative -ieq 'FixPluginTypesSerialization.cfg' -and $script:currentPackage -match '^[^-]+-FixPluginTypesSerialization-')
                        if ($preferIncoming) {
                            $backupOwner = $owner
                            $backupSource = $target
                        } else {
                            $backupOwner = $script:currentPackage
                            $backupSource = $_.FullName
                        }
                        $backupRoot = Join-Path (Join-Path $script:gameRoot 'ModPackageInfo\ConfigConflicts') $backupOwner
                        $backup = Join-Path $backupRoot $relative
                        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $backup) | Out-Null
                        if (Test-Path -LiteralPath $backup) { $backup += '.' + [guid]::NewGuid().ToString('N') + '.bak' }
                        Copy-Item -LiteralPath $backupSource -Destination $backup
                        if ($preferIncoming) {
                            Copy-Item -LiteralPath $_.FullName -Destination $target -Force
                            $script:configOwners[$target] = $script:currentPackage
                        }
                        $message = "Config collision: $relative | kept: $($script:configOwners[$target]) | backup: $backupOwner"
                        $script:configConflicts.Add($message)
                        Write-Warning $message
                    } else { throw "File collision: $target" }
                }
            } else {
                Copy-Item -LiteralPath $_.FullName -Destination $target
                $script:configOwners[$target] = $script:currentPackage
            }
        }
    }
}
function Test-ConfigCollision {
    $test = Join-Path $base ('selftest-v19-' + [guid]::NewGuid().ToString('N'))
    $script:gameRoot = Join-Path $test 'game'
    $dest = Join-Path (Join-Path $script:gameRoot 'BepInEx') 'config'
    $one = Join-Path $test 'one'
    $two = Join-Path $test 'two'
    $name = 'FixPluginTypesSerialization.cfg'
    try {
        New-Item -ItemType Directory -Force -Path $one,$two | Out-Null
        Set-Content -LiteralPath (Join-Path $one $name) -Value 'base pack config'
        Set-Content -LiteralPath (Join-Path $two $name) -Value 'fix package config'
        $script:currentPackage = 'BepInEx-BepInExPack-5.4.2100'
        Copy-Tree $one $dest
        $script:currentPackage = 'Test-FixPluginTypesSerialization-1.0.0'
        Copy-Tree $two $dest
        if ((Get-Content -LiteralPath (Join-Path $dest $name) -Raw).Trim() -ne 'fix package config') { throw 'Self-test: expected fix config to win.' }
        $backup = Join-Path (Join-Path (Join-Path $script:gameRoot 'ModPackageInfo') 'ConfigConflicts') 'BepInEx-BepInExPack-5.4.2100'
        if (!(Test-Path -LiteralPath (Join-Path $backup $name))) { throw 'Self-test: original config was not backed up.' }
        if ($script:configConflicts.Count -ne 1) { throw 'Self-test: collision was not logged.' }
        Write-Host 'SELF-TEST OK: FixPluginTypesSerialization.cfg collision handled.' -ForegroundColor Green
    } finally {
        if (Test-Path -LiteralPath $test) { Assert-DirectChild $test $base; Remove-Item -LiteralPath $test -Recurse -Force }
        $script:configConflicts.Clear()
        $script:configOwners.Clear()
        $script:currentPackage = ''
        $script:gameRoot = ''
    }
}
function Test-CegaCliHealth([string]$cli) {
    $probe = New-Object Diagnostics.Process
    try {
        $probe.StartInfo.FileName = $cli
        $probe.StartInfo.Arguments = 'doctor'
        $probe.StartInfo.UseShellExecute = $false
        $probe.StartInfo.CreateNoWindow = $true
        $probe.StartInfo.RedirectStandardOutput = $true
        $probe.StartInfo.RedirectStandardError = $true
        $probe.StartInfo.EnvironmentVariables['DOTNET_DISABLE_GUI_ERRORS'] = '1'
        if (!$probe.Start()) { return $false }
        if (!$probe.WaitForExit(10000)) {
            $probe.Kill()
            Write-Host 'Проверка .NET не ответила за 10 секунд.'
            return $false
        }
        return $probe.ExitCode -eq 0
    } catch {
        Write-Host ('Не удалось запустить проверку .NET: ' + $_.Exception.Message)
        return $false
    } finally { $probe.Dispose() }
}
function Initialize-CegaRuntime {
    $specPath = Join-Path $base 'source\runtime.json'
    if (!(Test-Path -LiteralPath $specPath -PathType Leaf)) { return $false }
    $spec = Get-Content -LiteralPath $specPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $runtimeDirectory = Join-Path $env:LOCALAPPDATA ("CEGA Company\Runtime\" + $spec.version)
    $marker = Join-Path $runtimeDirectory '.cega-runtime-ok'
    $dotnet = Join-Path $runtimeDirectory 'dotnet.exe'
    if ((Test-Path -LiteralPath $dotnet -PathType Leaf) -and (Test-Path -LiteralPath $marker -PathType Leaf) -and ((Get-Content -LiteralPath $marker -Raw).Trim() -eq $spec.sha512)) {
        $env:DOTNET_ROOT = $runtimeDirectory
        return $true
    }
    $temp = Join-Path ([IO.Path]::GetTempPath()) ("cega-runtime-" + [guid]::NewGuid().ToString('N') + '.zip')
    $stage = Join-Path ([IO.Path]::GetTempPath()) ("cega-runtime-" + [guid]::NewGuid().ToString('N'))
    try {
        for ($attempt = 1; $attempt -le 2; $attempt++) {
            try {
                Write-Host "Скачивание .NET $($spec.version) с Microsoft. Попытка $attempt из 2."
                Invoke-WebRequest -UseBasicParsing -Uri $spec.url -OutFile $temp -TimeoutSec 120
                $hash = (Get-FileHash -LiteralPath $temp -Algorithm SHA512).Hash.ToLowerInvariant()
                if ($hash -ne $spec.sha512) { throw "Runtime hash does not match the pinned value." }
                break
            } catch {
                if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
                if ($attempt -eq 2) { throw }
                Start-Sleep -Seconds (2 * $attempt)
            }
        }
        New-Item -ItemType Directory -Force -Path $stage | Out-Null
        [IO.Compression.ZipFile]::ExtractToDirectory($temp, $stage)
        if (Test-Path -LiteralPath $runtimeDirectory) { Remove-Item -LiteralPath $runtimeDirectory -Recurse -Force }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $runtimeDirectory) | Out-Null
        Move-Item -LiteralPath $stage -Destination $runtimeDirectory
        Set-Content -LiteralPath $marker -Value $spec.sha512 -Encoding ASCII
        $env:DOTNET_ROOT = $runtimeDirectory
        return $true
    } catch {
        Write-Host ("Runtime не получен: " + $_.Exception.Message)
        return $false
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
        if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    }
}
function Enter-CegaInstallLock {
    New-Item -ItemType Directory -Force -Path $cache | Out-Null
    $lockPath = Join-Path $cache '.cega-install.lock'
    for ($attempt = 0; ; $attempt++) {
        try {
            $script:installLock = [IO.File]::Open($lockPath, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
            return
        } catch {
            $cause = $_.Exception.GetBaseException()
            $code = $cause.HResult -band 0xffff
            if ($cause -is [IO.IOException] -and $code -in 32, 33) {
                if ($attempt -ge 3) { throw "Кеш установки занят другим процессом: $lockPath" }
                Start-Sleep -Milliseconds 200
                continue
            }
            throw "Не удалось открыть файл блокировки кеша '$lockPath': $($cause.Message)"
        }
    }
}
function Invoke-CegaPackageDownload([string[]]$PackageIds) {
    if ($env:CEGA_POWERSHELL_ONLY -eq '1') {
        $script:downloadEngine = 'PowerShell'
        Write-Host 'Download Engine : PowerShell'
        return
    }
    $cli = Join-Path $base 'installer\CEGA.Cli.exe'
    $ready = $false
    if (Test-Path -LiteralPath $cli -PathType Leaf) {
        Write-Host 'Проверка среды .NET для установщика…'
        $previousRoot = $env:DOTNET_ROOT
        if (Test-CegaCliHealth $cli) { $ready = $true }
        else {
            if ((Initialize-CegaRuntime) -and (Test-CegaCliHealth $cli)) { $ready = $true }
            else { if ($null -eq $previousRoot) { Remove-Item Env:DOTNET_ROOT -ErrorAction SilentlyContinue } else { $env:DOTNET_ROOT = $previousRoot } }
        }
    }
    if (!$ready) {
        $script:downloadEngine = 'PowerShell'
        Write-Host 'Download Engine : PowerShell'
        if (Test-Path -LiteralPath $cli -PathType Leaf) { Write-Host 'C# CLI не запустился. Скачивание остаётся на прежнем коде. Проверка архива при ошибке C# не обходится.' }
        else { Write-Host 'C# CLI нет в этой копии. Скачивание остаётся на прежнем коде.' }
        return
    }
    $operation = [guid]::NewGuid().ToString('N')
    $list = Join-Path $cache ("cega-download-" + $operation + '.txt')
    $extractList = $null
    try {
        $PackageIds | Set-Content -LiteralPath $list -Encoding UTF8
        $arguments = @('download', '--cache', $cache, '--list', $list, '--json', '--parent-lock')
        foreach ($readCache in $readCaches) { $arguments += @('--read-cache', $readCache) }
        Write-Host "Проверка кеша и скачивание пакетов Thunderstore ($($PackageIds.Count))…"
        $output = & $cli @arguments
        if ($LASTEXITCODE -ne 0) {
            $reasons = @()
            try {
                $text = if ($output -is [array]) { $output -join "`n" } else { [string]$output }
                $parsed = $text | ConvertFrom-Json
                foreach ($item in @($parsed.results)) {
                    if ($item.status -eq 'failed') { $reasons += ([string]$item.id + ': ' + [string]$item.error) }
                }
            } catch {}
            if ($reasons.Count) { throw ("Не скачались пакеты:`n" + ($reasons -join "`n")) }
            throw "C# download failed with exit $LASTEXITCODE. A second downloader will not continue."
        }
        $batch = $output | ConvertFrom-Json
        if ($batch.engine -ne 'C#') { throw 'C# download returned an unexpected response.' }
        foreach ($item in @($batch.results)) {
            if ($item.status -eq 'failed') { throw ("Package failed validation: " + $item.id + ": " + $item.error) }
            $script:validatedPackages[[string]$item.id] = [string]$item.path
        }
        foreach ($id in $PackageIds) {
            if (!$script:validatedPackages.ContainsKey($id)) { throw "C# did not return a validated path for $id" }
        }
        $extractList = Join-Path $cache ("cega-extract-" + $operation + '.txt')
        $lines = foreach ($item in @($batch.results)) { [string]$item.id + "`t" + [string]$item.path + "`t" + [string]$item.status + "`t" + [string]$item.sha256 }
        $lines | Set-Content -LiteralPath $extractList -Encoding UTF8
        Write-Host "Распаковка и проверка пакетов ($($PackageIds.Count))…"
        $extracted = & $cli extract --cache $cache --list $extractList --json --parent-lock
        if ($LASTEXITCODE -ne 0) { throw "C# extract failed with exit $LASTEXITCODE. A second extractor will not continue." }
        $extractBatch = $extracted | ConvertFrom-Json
        foreach ($item in @($extractBatch.results)) {
            if ($item.status -eq 'failed') { throw ("Package extract failed: " + $item.id + ": " + $item.error) }
            $script:extractedPackages[[string]$item.id] = [string]$item.path
        }
        $script:downloadEngine = 'C#'
        Write-Host 'Download Engine : C#'
    } finally {
        foreach ($path in @($list, $extractList)) {
            if ($path -and (Test-Path -LiteralPath $path)) { Remove-Item -LiteralPath $path -Force }
        }
    }
}
function Build {
    Enter-CegaInstallLock
    try {
    $locked = @(Get-Content -LiteralPath (Join-Path $base 'MODS-LOCK.txt') | Where-Object { $_.Trim() })
    $downloadIds = @(Get-CegaDownloadPackageIds $locked)
    if ($UseCegaPackageCache) {
        Write-Host 'Download Engine : CEGA API'
        Import-CegaPackageCache $cache $downloadIds
    } else { Invoke-CegaPackageDownload $downloadIds }
    foreach ($id in $roots) { Add-Package $id.Trim() }
    while ($queue.Count -gt 0) {
        $id = $queue.Dequeue()
        $key = $id.Substring(0,$id.LastIndexOf('-'))
        if ($selected[$key] -ne $id) { continue }
        $file = Get-Package $id
        $manifest = Read-Manifest $file
        # The Minecraft package is repurposed as background-only audio content.
        # Its old boombox loader dependencies are intentionally not installed.
        # Y4NGZContent is a voice-only resource source here. Its menu, music,
        # cosmetics and associated loader dependencies are deliberately unused.
        if ($key -notin @('Lodgercat-Minecraft_Boombox','Y4NGZ313-Y4NGZContent')) {
            foreach ($dep in @($manifest.dependencies)) {
                # The author explicitly supports NightOfTheLivingMimic without
                # its optional Twitch integration. No Twitch client is bundled.
                if ($key -eq 'slayer6409-NightOfTheLivingMimic' -and $dep -like 'Zehs-TwitchChatAPI-*') { continue }
                if ($dep) { Add-Package $dep }
            }
        }
    }
    # Put the base loader first, then all other selected packages in stable order.
    $ids = @($selected.Values | Sort-Object -Property @{Expression={ if ($_ -like 'BepInEx-BepInExPack-*') { 0 } else { 1 } }}, @{Expression={ $_ }})
    if (@(Compare-Object $locked $ids).Count) { throw 'Resolved dependencies differ from MODS-LOCK.txt. Regenerate the release lock and mod list before publishing.' }
    Write-Host "Resolved $($ids.Count) packages, including dependencies."
    $stage = Join-Path ([IO.Path]::GetTempPath()) ('CC-' + [guid]::NewGuid().ToString('N').Substring(0,8))
    $game = Join-Path $stage 'game'
    $script:gameRoot = $game
    $unpack = Join-Path $stage 'unpack'
    New-Item -ItemType Directory -Force -Path $game,$unpack | Out-Null
    try {
        # Extract all selected archives in one run, each to its own directory.
        $packageSources = @{}
        foreach ($id in $ids) {
            if ($script:extractedPackages.ContainsKey($id)) {
                $packageSources[$id] = $script:extractedPackages[$id]
                continue
            }
            $file = Get-Package $id
            $source = Join-Path $unpack $id
            Write-Host "Extracting $id"
            if (Test-Path -LiteralPath $file -PathType Container) { Copy-Tree $file $source }
            else { [IO.Compression.ZipFile]::ExtractToDirectory($file,$source) }
            $packageSources[$id] = $source
        }
        foreach ($id in $ids) {
            $script:currentPackage = $id
            $key = $id.Substring(0,$id.LastIndexOf('-'))
            $source = $packageSources[$id]
            if ($key -eq 'BepInEx-BepInExPack') {
                $pack = Join-Path $source 'BepInExPack'
                if (!(Test-Path -LiteralPath $pack -PathType Container)) { throw 'Unexpected BepInExPack layout.' }
                Copy-Tree $pack $game
                continue
            }
            $bep = Join-Path $game 'BepInEx'
            $plugin = Join-Path (Join-Path $bep 'plugins') $key
            if ($key -eq 'Y4NGZ313-Y4NGZContent') {
                $voices=@(Get-ChildItem -LiteralPath $source -Recurse -File -Filter 'y4ngz-stranger-voice.bundle')
                if ($voices.Count -ne 1) { throw 'Expected exactly one official Stranger voice bundle.' }
                New-Item -ItemType Directory -Path $plugin -Force | Out-Null
                Copy-Item -LiteralPath $voices[0].FullName -Destination (Join-Path $plugin 'y4ngz-stranger-voice.bundle')
                continue
            }
            $metadata = @('manifest.json','README.md','CHANGELOG.md','icon.png','LICENSE','LICENSE.md','LICENSE.txt')
            Get-ChildItem -LiteralPath $source -Force | ForEach-Object {
                if ($metadata -contains $_.Name) { return }
                if ($_.PSIsContainer -and $_.Name -eq 'BepInEx') {
                    Get-ChildItem -LiteralPath $_.FullName -Force | ForEach-Object {
                        if ($_.PSIsContainer -and $_.Name -eq 'plugins') { Copy-Tree $_.FullName $plugin }
                        elseif ($_.PSIsContainer -and $_.Name -eq 'patchers') { Copy-Tree $_.FullName (Join-Path (Join-Path $bep 'patchers') $key) }
                        elseif ($_.PSIsContainer) { Copy-Tree $_.FullName (Join-Path $bep $_.Name) }
                        else { throw "Unexpected BepInEx root file: $($_.FullName)" }
                    }
                } elseif ($_.PSIsContainer -and $_.Name -eq 'plugins') { Copy-Tree $_.FullName $plugin }
                elseif ($_.PSIsContainer -and $_.Name -eq 'patchers') { Copy-Tree $_.FullName (Join-Path (Join-Path $bep 'patchers') $key) }
                elseif ($_.PSIsContainer -and $_.Name -in @('config','core','monomod')) { Copy-Tree $_.FullName (Join-Path $bep $_.Name) }
                else {
                    New-Item -ItemType Directory -Force -Path $plugin | Out-Null
                    $target = Join-Path $plugin $_.Name
                    if ($_.PSIsContainer) { Copy-Tree $_.FullName $target }
                    else {
                        if (Test-Path -LiteralPath $target) {
                            if ((Get-FileHash -LiteralPath $_.FullName).Hash -ne (Get-FileHash -LiteralPath $target).Hash) { throw "File collision: $target" }
                        } else { Copy-Item -LiteralPath $_.FullName -Destination $target }
                    }
                }
            }
        }
        & (Join-Path $base 'source\Build-SpectatorBodyCam.ps1') -GamePath $script:targetGame -BepRoot (Join-Path $game 'BepInEx')
        Apply-CegaPresets (Join-Path $game 'BepInEx')
        $soundPack = Join-Path $game 'BepInEx/plugins/LethalResonance-LETHALRESONANCE/LethalResonance/sound_pack.json'
        $soundText = Get-Content -LiteralPath $soundPack -Raw
        $menuTheme = '("EnabledSounds:menu_theme"\s*:\s*\{[^}]*?"default"\s*:\s*)true'
        if ($soundText -notmatch $menuTheme) { throw 'Unexpected LETHALRESONANCE menu theme setting.' }
        [IO.File]::WriteAllText($soundPack, ($soundText -replace $menuTheme, '${1}false'), [Text.UTF8Encoding]::new($false))
        if (!($ids -match '-FacilityMeltdown-')) {
            $meltdown=Join-Path (Split-Path -Parent $soundPack) 'replacers/meltdown.json'
            $preset=Get-Content -LiteralPath $meltdown -Raw | ConvertFrom-Json
            $mappings=@('#FacilityMeltdown:warning_voice','#FacilityMeltdown:music')
            $remaining=@($preset.replacements | Where-Object { $_.matches -notin $mappings })
            if ($preset.replacements.Count - $remaining.Count -ne 2) { throw 'Unexpected LETHALRESONANCE FacilityMeltdown mappings.' }
            $preset.replacements=$remaining
            [IO.File]::WriteAllText($meltdown,($preset | ConvertTo-Json -Depth 40),[Text.UTF8Encoding]::new($false))
        }
        Disable-CegaOnlineTranslators (Join-Path $game 'BepInEx')
        Repair-CegaCasinoApi (Join-Path $game 'BepInEx')
        Repair-CegaManuLogger (Join-Path $game 'BepInEx')
        Repair-CegaTextGetter (Join-Path $game 'BepInEx')
        Repair-CegaOpenLibTerminal (Join-Path $game 'BepInEx')
        Assert-CegaBuild (Join-Path $game 'BepInEx') $ids
        $ids | Set-Content -LiteralPath (Join-Path $game 'MODS-LOCK.txt') -Encoding UTF8
        # Keep original package documentation and licenses separately.
        $docs = Join-Path $game 'ModPackageInfo'
        foreach ($id in $ids) {
            $src = $packageSources[$id]
            $dest = Join-Path $docs $id
            New-Item -ItemType Directory -Force -Path $dest | Out-Null
            Get-ChildItem -LiteralPath $src -File | Where-Object { $_.Name -match '^(manifest\.json|readme|changelog|licen[cs]e|copying|notice)' } | Copy-Item -Destination $dest
        }
        if ($script:configConflicts.Count -gt 0) {
            $script:configConflicts | Set-Content -LiteralPath (Join-Path $game 'CONFIG-CONFLICTS.txt') -Encoding UTF8
        }
        $suffix = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,6)
        $output = Join-Path $base 'BepInEx'
        $report = Join-Path $base ('BuildInfo-' + $suffix)
        $builtBep = Join-Path $game 'BepInEx'
        if (!(Test-Path -LiteralPath (Join-Path $builtBep 'plugins') -PathType Container)) { throw 'Missing built plugins folder.' }
        # Publish reports and optional loader root files separately, not inside plugins.
        New-Item -ItemType Directory -Path $report | Out-Null
        Get-ChildItem -LiteralPath $game -Force | Where-Object { $_.Name -ne 'BepInEx' } | Move-Item -Destination $report
        $backup = $null
        if (Test-Path -LiteralPath $output) {
            $backup = Join-Path $base ('BepInEx-backup-' + $suffix)
            Assert-DirectChild $output $base
            Assert-DirectChild $backup $base
            Move-Item -LiteralPath $output -Destination $backup
        }
        try {
            Move-Item -LiteralPath $builtBep -Destination $output
        } catch {
            if ($backup -and !(Test-Path -LiteralPath $output)) { Move-Item -LiteralPath $backup -Destination $output }
            throw
        }
        try {
            Remove-CegaOldChildren $base 'BepInEx-backup-*' 2
            Remove-CegaOldChildren $base 'BuildInfo-*' 2
        } catch { Write-Warning "Old copies were kept: $($_.Exception.Message)" }
        Write-Host "SUCCESS: $(Join-Path $output 'plugins')" -ForegroundColor Green
        Write-Host "BepInEx folder: $output" -ForegroundColor Green
        Write-Host "Reports: $report"
        Write-Host "Config conflicts handled: $($script:configConflicts.Count)"
        if ($BuildOnly) {
            Write-Host 'BUILD ONLY: game files were not changed.'
        } else {
            $installedBackup = Install-LethalMods $script:targetGame $output $report
            @("Game: $script:targetGame", "Backup: $installedBackup", "Reports: $report") | Set-Content -LiteralPath (Join-Path $base 'LAST-INSTALL.txt') -Encoding UTF8
        }

    } finally {
        if (Test-Path -LiteralPath $stage) { Assert-DirectChild $stage ([IO.Path]::GetTempPath()); Remove-Item -LiteralPath $stage -Recurse -Force }
    }
    } finally {
        if ($script:installLock) { $script:installLock.Dispose(); $script:installLock = $null }
    }
}
try {
    if ($SelfTestOnly) { Test-CegaPolicy; Test-ConfigCollision; exit 0 }
    $script:targetGame = Find-LethalCompany $GamePath
    Write-Host "GAME FOUND: $script:targetGame" -ForegroundColor Cyan
    if ($FindGameOnly) { exit 0 }
    if (!$BuildOnly) { Assert-GameClosed $script:targetGame }
    Test-ConfigCollision
    Test-CegaPolicy
    Build
    if ($BuildOnly) {
        Write-Host 'ГОТОВО: скачивание и сборка завершены. Режим без установки.' -ForegroundColor Green
    } else {
        Write-Host 'ГОТОВО: скачивание, сборка и установка завершены.' -ForegroundColor Green
    }
} catch { Write-Host "НЕ ГОТОВО: $($_.Exception.Message)" -ForegroundColor Red; Write-Host 'Downloaded packages are retained for retry.'; exit 1 }
