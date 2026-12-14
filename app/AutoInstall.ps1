. (Join-Path $PSScriptRoot 'Common.ps1')

function Get-LethalCompanyInLibrary([string]$Library) {
    $apps = Join-Path $Library 'steamapps'
    $manifest = Join-Path $apps 'appmanifest_1966720.acf'
    $installDir = 'Lethal Company'
    if (Test-Path -LiteralPath $manifest -PathType Leaf) {
        $acf = Get-Content -LiteralPath $manifest -Raw
        if ($acf -match '"installdir"\s+"([^"\r\n]+)"') { $installDir = $Matches[1] }
    }
    # A manifest must never redirect the installer outside steamapps/common.
    if ($installDir -in @('.', '..') -or $installDir -match '[\\/:]') { return }
    $game = Join-Path (Join-Path $apps 'common') $installDir
    if (Test-Path -LiteralPath (Join-Path $game 'Lethal Company.exe') -PathType Leaf) {
        [IO.Path]::GetFullPath($game).TrimEnd('\')
    }
}

function Get-SteamLibraries([string[]]$SteamRoots) {
    foreach ($steamRoot in $SteamRoots) {
        if (!$steamRoot) { continue }
        $steamRoot
        foreach ($relative in @('steamapps\libraryfolders.vdf', 'config\libraryfolders.vdf')) {
            $vdf = Join-Path $steamRoot $relative
            if (!(Test-Path -LiteralPath $vdf -PathType Leaf)) { continue }
            $content = Get-Content -LiteralPath $vdf -Raw
            foreach ($match in [regex]::Matches($content, '"path"\s+"([^"\r\n]+)"|"\d+"\s+"([A-Za-z]:[^"\r\n]+)"')) {
                $value = $match.Groups[1].Value
                if (!$value) { $value = $match.Groups[2].Value }
                $value.Replace('\\', '\')
            }
        }
    }
}

function Find-LethalCompany([string]$ExplicitPath) {
    if ($ExplicitPath) {
        $resolved = (Resolve-Path -LiteralPath $ExplicitPath -ErrorAction Stop).ProviderPath
        if (!(Test-Path -LiteralPath (Join-Path $resolved 'Lethal Company.exe') -PathType Leaf)) {
            throw 'GamePath must be the folder containing Lethal Company.exe.'
        }
        return [IO.Path]::GetFullPath($resolved).TrimEnd('\')
    }
    $steamRoots = @()
    foreach ($key in @('HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam')) {
        $item = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
        if ($item.SteamPath) { $steamRoots += $item.SteamPath }
        if ($item.InstallPath) { $steamRoots += $item.InstallPath }
    }
    foreach ($process in @(Get-Process -Name steam -ErrorAction SilentlyContinue)) {
        try { if ($process.Path) { $steamRoots += Split-Path -Parent $process.Path } } catch { }
    }
    foreach ($drive in @(Get-PSDrive -PSProvider FileSystem)) {
        foreach ($relative in @('Steam', 'SteamLibrary', 'Program Files (x86)\Steam', 'Program Files\Steam')) {
            $candidate = Join-Path $drive.Root $relative
            if (Test-Path -LiteralPath $candidate -PathType Container) { $steamRoots += $candidate }
        }
    }
    $games = @(Get-SteamLibraries ($steamRoots | Select-Object -Unique) | Select-Object -Unique | ForEach-Object {
        Get-LethalCompanyInLibrary $_
    } | Sort-Object -Unique)
    if ($games.Count -eq 0) { throw 'Lethal Company not found in Steam libraries. Run START.cmd "D:\path\to\Lethal Company" to specify its folder.' }
    if ($games.Count -gt 1) { throw ("Multiple installations found. Specify one with START.cmd: " + ($games -join '; ')) }
    return $games[0]
}

function Assert-GameClosed([string]$Target) {
    if (Get-Process -Name 'Lethal Company' -ErrorAction SilentlyContinue) {
        throw 'Close Lethal Company before installing mods.'
    }
}

function Protect-CegaDiagnosticsChoice([string]$Game, [string]$StagedBep) {
    $old = Join-Path $Game 'BepInEx\config\cega.company.diagnostics.cfg'
    $new = Join-Path $StagedBep 'config\cega.company.diagnostics.cfg'
    if (!(Test-Path -LiteralPath $old -PathType Leaf) -or !(Test-Path -LiteralPath $new -PathType Leaf)) { return }
    $text = [IO.File]::ReadAllText($old)
    $pref = Join-Path $env:LOCALAPPDATA 'CEGA Company\Preferences.json'
    $cfgOff = $text -match '(?m)^Upload = false\s*$' -or $text -match '(?m)^Mode = Off\s*$'
    $prefOff = $false
    if (Test-Path -LiteralPath $pref -PathType Leaf) {
        $raw = [IO.File]::ReadAllText($pref)
        if ($raw -match '"upload"\s*:\s*false') { $prefOff = $true }
        elseif ($raw -notmatch '"upload"\s*:\s*true') { $prefOff = $true }
    }
    if (-not $cfgOff -and -not $prefOff) { return }
    if ($cfgOff) {
        $folder = Join-Path $env:LOCALAPPDATA 'CEGA Company'
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        $temp = $pref + '.tmp'
        [IO.File]::WriteAllText($temp, '{"upload":false}')
        if (Test-Path -LiteralPath $pref -PathType Leaf) {
            $backup = $pref + '.bak'
            [IO.File]::Replace($temp, $pref, $backup)
            if (Test-Path -LiteralPath $backup) { Remove-Item -LiteralPath $backup -Force }
        } else { [IO.File]::Move($temp, $pref) }
    }
    $updated = [IO.File]::ReadAllText($new)
    $updated = [regex]::Replace($updated, '(?m)^Upload = true\s*$', 'Upload = false')
    $updated = [regex]::Replace($updated, '(?m)^Mode = .*$', 'Mode = Off')
    if ($updated -notmatch '(?m)^Upload = false\s*$') { $updated = $updated.TrimEnd() + "`r`nUpload = false`r`n" }
    [IO.File]::WriteAllText($new, $updated)
}

function Assert-DirectChild([string]$Path, [string]$Parent) {
    $full = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    $expected = [IO.Path]::GetFullPath($Parent).TrimEnd('\')
    if ((Split-Path -Parent $full) -ine $expected) { throw "Unsafe destination: $Path" }
}

function Remove-CegaOldChildren([string]$Parent, [string]$Filter, [int]$Keep = 2) {
    if ($Keep -lt 1) { throw 'At least one copy must be retained.' }
    if (!(Test-Path -LiteralPath $Parent -PathType Container)) { return }
    $parentFull = [IO.Path]::GetFullPath($Parent).TrimEnd('\')
    if ((Get-Item -LiteralPath $parentFull -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing to prune a link: $parentFull" }
    $items = @(Get-ChildItem -LiteralPath $parentFull -Force -Directory -Filter $Filter | Sort-Object LastWriteTime, Name -Descending)
    $removed = 0
    foreach ($old in @($items | Select-Object -Skip $Keep)) {
        Assert-DirectChild $old.FullName $parentFull
        if ($old.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing to delete a link: $($old.FullName)" }
        Remove-Item -LiteralPath $old.FullName -Recurse -Force -ErrorAction Stop
        $removed++
    }
    if ($removed -gt 0) { Write-Host "Kept $Keep newest copies in $parentFull and removed $removed older ones." }
}

function Backup-LethalSaves([string]$Backup, [string]$SaveRoot = (Join-Path $env:USERPROFILE 'AppData\LocalLow\ZeekerssRBLX\Lethal Company')) {
    if (!(Test-Path -LiteralPath $SaveRoot -PathType Container)) { return }
    $items = @((Get-Item -LiteralPath $SaveRoot -Force)) + @(Get-ChildItem -LiteralPath $SaveRoot -Recurse -Force -ErrorAction Stop)
    if (@($items | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw 'Save directory contains a link/junction; backup stopped.' }
    $destination = Join-Path $Backup 'PlayerSaves'
    Assert-DirectChild $destination $Backup
    if (Test-Path -LiteralPath $destination) { throw 'Save backup destination already exists.' }
    Copy-Item -LiteralPath $SaveRoot -Destination $destination -Recurse -Force -ErrorAction Stop
    foreach ($file in @($items | Where-Object { !$_.PSIsContainer })) {
        $relative = $file.FullName.Substring([IO.Path]::GetFullPath($SaveRoot).TrimEnd('\').Length).TrimStart('\')
        $copy = Join-Path $destination $relative
        if ((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash) { throw "Save backup verification failed: $relative" }
    }
    Write-Host "Player saves copied and verified: $destination"
}
function Get-CegaContentStamp([string]$ReleaseRoot) {
    $payload = Get-CegaPayloadRoot $ReleaseRoot
    $parts = New-Object System.Collections.Generic.List[string]
    $parts.Add((Get-FileHash -LiteralPath (Join-Path $payload 'MODS-LOCK.txt') -Algorithm SHA256).Hash)
    foreach ($name in @('Presets.ps1','Compatibility.ps1','Validation.ps1','Build.ps1')) {
        $parts.Add($name + '=' + (Get-FileHash -LiteralPath (Join-Path $payload $name) -Algorithm SHA256).Hash)
    }
    foreach ($script in @(Get-ChildItem -LiteralPath (Join-Path $payload 'source') -Filter 'Repair-*.ps1' | Sort-Object Name)) {
        $parts.Add($script.Name + '=' + (Get-FileHash -LiteralPath $script.FullName -Algorithm SHA256).Hash)
    }
    $plugins = Join-Path $payload 'extras\BepInEx\plugins'
    if (Test-Path -LiteralPath $plugins -PathType Container) {
        foreach ($dll in @(Get-ChildItem -LiteralPath $plugins -Recurse -Filter '*.dll' -File | Sort-Object FullName)) {
            $parts.Add($dll.FullName.Substring($plugins.Length) + '=' + (Get-FileHash -LiteralPath $dll.FullName -Algorithm SHA256).Hash)
        }
    }
    $bytes = [Text.Encoding]::UTF8.GetBytes(($parts -join "`n"))
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose() }
}
function Install-LethalMods([string]$Target, [string]$BuiltBep, [string]$Report) {
    Assert-GameClosed $Target
    if (!(Test-Path -LiteralPath (Join-Path $Target 'Lethal Company.exe') -PathType Leaf)) { throw 'Game executable is missing.' }
    if (!(Test-Path -LiteralPath (Join-Path $BuiltBep 'core\BepInEx.Preloader.dll') -PathType Leaf)) { throw 'Built loader is missing.' }
    if (!(Test-Path -LiteralPath (Join-Path $BuiltBep 'plugins') -PathType Container)) { throw 'Built plugins are missing.' }
    foreach ($name in @('winhttp.dll', 'doorstop_config.ini')) {
        if (!(Test-Path -LiteralPath (Join-Path $Report $name) -PathType Leaf)) { throw "Built loader file missing: $name" }
    }
    $parent = Split-Path -Parent $Target
    $suffix = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8)
    $stage = Join-Path $parent ('LethalCompany-Cega-stage-' + $suffix)
    $backupRoot = Join-Path $parent 'LethalCompany-ModBackups'
    $backup = Join-Path $backupRoot $suffix
    Assert-DirectChild $stage $parent
    Assert-DirectChild $backupRoot $parent
    Assert-DirectChild $backup $backupRoot
    $names = @('BepInEx', 'winhttp.dll', 'doorstop_config.ini', 'CegaCompany-install.json')
    foreach ($path in @($Target, $BuiltBep, $parent, $backupRoot) + @($names | ForEach-Object { Join-Path $Target $_ })) {
        if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Refusing to replace a link/junction: $path"
        }
    }
    New-Item -ItemType Directory -Path $stage -ErrorAction Stop | Out-Null
    $saved = New-Object 'System.Collections.Generic.List[string]'
    $installed = New-Object 'System.Collections.Generic.List[string]'
    try {
        Copy-Item -LiteralPath $BuiltBep -Destination (Join-Path $stage 'BepInEx') -Recurse -ErrorAction Stop
        Protect-CegaDiagnosticsChoice $Target (Join-Path $stage 'BepInEx')
        foreach ($name in @('winhttp.dll', 'doorstop_config.ini')) {
            Copy-Item -LiteralPath (Join-Path $Report $name) -Destination (Join-Path $stage $name) -ErrorAction Stop
        }
        $release = Get-CegaVersion $PSScriptRoot
        $lockPath = Join-Path $Report 'MODS-LOCK.txt'
        $lockHash = if (Test-Path -LiteralPath $lockPath) { (Get-FileHash -LiteralPath $lockPath -Algorithm SHA256).Hash } else { $null }
        $installId = if ($lockHash) { $release.version + ':' + $lockHash } else { [string]$release.version }
        Write-CegaJson (Join-Path $stage 'CegaCompany-install.json') ([ordered]@{
            schemaVersion=1; product='Cega Company'; version=$release.version; repository=$release.repository
            installId=$installId; installedAtUtc=[DateTime]::UtcNow.ToString('o'); modLockSha256=$lockHash
            contentStamp=(Get-CegaContentStamp $PSScriptRoot)
        })
        Assert-GameClosed $Target
        New-Item -ItemType Directory -Path $backup -ErrorAction Stop | Out-Null
        Backup-LethalSaves $backup
        try {
            foreach ($name in $names) {
                $old = Join-Path $Target $name
                Assert-DirectChild $old $Target
                if (Test-Path -LiteralPath $old) {
                    Move-Item -LiteralPath $old -Destination (Join-Path $backup $name) -ErrorAction Stop
                    $saved.Add($name)
                }
            }
            foreach ($name in $names) {
                Move-Item -LiteralPath (Join-Path $stage $name) -Destination (Join-Path $Target $name) -ErrorAction Stop
                $installed.Add($name)
            }
        } catch {
            $installError = $_
            # Keep failed new files in the staging directory; never delete the backup.
            foreach ($name in $installed) {
                Move-Item -LiteralPath (Join-Path $Target $name) -Destination (Join-Path $stage $name) -ErrorAction Stop
            }
            foreach ($name in $saved) {
                Move-Item -LiteralPath (Join-Path $backup $name) -Destination (Join-Path $Target $name) -ErrorAction Stop
            }
            throw $installError
        }
        Write-Host "INSTALLED: $Target" -ForegroundColor Green
        Write-Host "Previous mod files saved outside the game: $backup" -ForegroundColor Yellow
        try { Remove-CegaOldChildren $backupRoot '*' 2 }
        catch { Write-Warning "Old copies were kept: $($_.Exception.Message)" }
        return $backup
    } finally {
        # Remove only the empty directory created by this installation.
        if ((Test-Path -LiteralPath $stage) -and @(Get-ChildItem -LiteralPath $stage -Force).Count -eq 0) {
            Assert-DirectChild $stage $parent
            Remove-Item -LiteralPath $stage -ErrorAction Stop
        } elseif (Test-Path -LiteralPath $stage) { Write-Warning "Staging files retained: $stage" }
    }
}
