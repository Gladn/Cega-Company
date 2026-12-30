function Get-CegaVersion([string]$Root) {
    $Root=Get-CegaPayloadRoot $Root
    $info = Get-Content -LiteralPath (Join-Path $Root 'version.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($info.product -ne 'Cega Company' -or $info.schemaVersion -ne 1 -or $info.version -notmatch '^\d+\.\d{2,}(\.\d+)?$') { throw 'Invalid Cega Company version.json.' }
    if ($info.repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$' -or $info.assetName -ne 'CegaCompany.zip') { throw 'Invalid GitHub release configuration.' }
    return $info
}

function Get-CegaPayloadRoot([string]$Root) {
    if (Test-Path -LiteralPath (Join-Path $Root 'app/version.json') -PathType Leaf) { return (Join-Path $Root 'app') }
    return $Root
}

function Get-CegaPublicHome([string]$ApplicationHome) {
    $parent=Split-Path -Parent $ApplicationHome
    if ($parent -and (Get-CegaPayloadRoot $parent) -ieq $ApplicationHome -and
        (Test-Path -LiteralPath (Join-Path $parent 'START.cmd') -PathType Leaf)) { return $parent }
    return $ApplicationHome
}

function Get-CegaReleaseNotes([string]$Root) {
    $payload = Get-CegaPayloadRoot $Root
    $config = Get-CegaVersion $payload
    $path = Join-Path $payload 'CHANGELOG.md'
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw 'CHANGELOG.md is missing from the release.' }
    $text = [IO.File]::ReadAllText($path)
    $headings = [regex]::Matches($text, '(?m)^## .*$')
    if (!$headings.Count) { throw 'CHANGELOG.md has no version sections.' }
    $current = $headings[0]
    $found = [regex]::Match($current.Value, '^## \[(\d+\.\d+(?:\.\d+)?)\] — \d{4}-\d{2}-\d{2}\r?$')
    if (!$found.Success) { throw 'CHANGELOG.md must start with a dated version section.' }
    $foundVersion = $found.Groups[1].Value
    if ($foundVersion -ne $config.version) {
        throw "CHANGELOG.md starts at $foundVersion, but version.json is $($config.version). Put the current release at the top before publishing."
    }
    $start = $current.Index + $current.Length
    $next = $null
    foreach ($heading in $headings) {
        if ($heading.Index -gt $current.Index) { $next = $heading; break }
    }
    $end = if ($next) { $next.Index } else { $text.Length }
    $body = $text.Substring($start, $end - $start).Trim().Replace("`r`n", "`n")
    if ($body -notmatch '(?m)^### (Добавлено|Изменено|Исправлено|Удалено)\s*$') { throw 'The changelog section has no player headings.' }
    if ($body -notmatch '(?m)^- \S') { throw "CHANGELOG.md section $($config.version) has no changes to publish." }
    return ("# Cega Company $($config.version)`n`n" + $body + "`n")
}

function Test-CegaServiceName([string]$Name) {
    return ($Name -in @('CegaCompany.ps1','Common.ps1','AutoInstall.ps1','Build.ps1','Remove.ps1','Update.ps1','Validation.ps1','Presets.ps1','Compatibility.ps1','MODS.md','CHANGELOG.md','CONFIGURATION.md','COMPATIBILITY.md','KNOWN-ISSUES.md','RUNTIME-VERIFICATION.md','TESTING.md','LOCALIZATION.md','version.json','mods.txt','MODS-LOCK.txt','release-manifest.json','extras','source','tests','package-cache','.cega','BepInEx','dist','LAST-INSTALL.txt') -or $Name -like 'BuildInfo-*' -or $Name -like 'BepInEx-backup-*')
}

function Set-CegaReleaseVisibility([string]$Root) {
    if (Test-Path -LiteralPath (Join-Path $Root 'app/version.json')) { return }
    if ((Split-Path -Leaf $Root) -eq 'app' -and (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $Root) 'START.cmd'))) { return }
    # Windows visibility only. Do not recurse, follow links, or alter personal files.
    if (!(Test-Path -LiteralPath $Root -PathType Container) -or (Test-Path -LiteralPath (Join-Path $Root '.git')) -or (Test-Path -LiteralPath (Join-Path $Root '.source-layout'))) { return }
    try { $items=@(Get-ChildItem -LiteralPath $Root -Force -ErrorAction Stop) }
    catch { Write-Warning 'Could not update release file visibility.'; return }
    foreach ($item in $items) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
        try {
            if (Test-CegaServiceName $item.Name) {
                $item.Attributes = $item.Attributes -bor [IO.FileAttributes]::Hidden
            } elseif ($item.Name -in @('START.cmd','README.md','Lethal_Company_Mods.md')) {
                $item.Attributes = $item.Attributes -band (-bnot [IO.FileAttributes]::Hidden)
            }
        } catch { Write-Warning ('Could not set file visibility: '+$item.Name) }
    }
}

function Get-CegaChildPath([string]$Root, [string]$Relative) {
    if (!$Relative -or [IO.Path]::IsPathRooted($Relative) -or $Relative -match '(^|[\\/])\.\.?([\\/]|$)|:') { throw "Unsafe relative path: $Relative" }
    $parent = [IO.Path]::GetFullPath($Root).TrimEnd('\')
    $full = [IO.Path]::GetFullPath((Join-Path $parent $Relative))
    if (!$full.StartsWith($parent+'\', [StringComparison]::OrdinalIgnoreCase)) { throw "Path escapes root: $Relative" }
    $probe = $full
    while ($probe -and $probe.Length -ge $parent.Length) {
        if ((Test-Path -LiteralPath $probe) -and ((Get-Item -LiteralPath $probe -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Refusing a link/junction: $probe" }
        if ($probe -eq $parent) { break }
        $probe = Split-Path -Parent $probe
    }
    return $full
}

function Write-CegaJson([string]$Path, $Value) {
    $parent = Split-Path -Parent $Path
    New-Item -ItemType Directory -Path $parent -Force | Out-Null
    $temporary = $Path + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllText($temporary, ($Value | ConvertTo-Json -Depth 12), [Text.UTF8Encoding]::new($true))
        if (Test-Path -LiteralPath $Path) { [IO.File]::Replace($temporary, $Path, [NullString]::Value) }
        else { [IO.File]::Move($temporary, $Path) }
    } finally {
        if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
    }
}

function Get-CegaInstalledVersion([string]$Game) {
    if (!$Game) { return 'не найдена' }
    $receipt = Join-Path $Game 'CegaCompany-install.json'
    if (Test-Path -LiteralPath $receipt -PathType Leaf) {
        try {
            $data = Get-Content -LiteralPath $receipt -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($data.product -eq 'Cega Company' -and $data.version -match '^\d+\.\d{2,}(\.\d+)?$') { return [string]$data.version }
        } catch { }
    }
    if (Test-Path -LiteralPath (Join-Path $Game 'BepInEx')) { return 'старая сборка без номера версии' }
    return 'не установлена'
}

function Get-CegaActiveRelease([string]$ApplicationHome, [string]$DefaultRoot) {
    $state = Get-CegaChildPath $ApplicationHome '.cega/active.json'
    if (!(Test-Path -LiteralPath $state -PathType Leaf)) { return $DefaultRoot }
    $active = Get-Content -LiteralPath $state -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($active.relativePath -notmatch '^\.cega/releases/[A-Za-z0-9.-]+$') { throw 'Invalid active release pointer.' }
    $root = Get-CegaChildPath $ApplicationHome $active.relativePath
    $version = Get-CegaVersion $root
    if ($version.version -ne $active.version) { throw 'Active release version mismatch.' }
    return $root
}
