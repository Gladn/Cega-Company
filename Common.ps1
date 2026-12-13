function Get-CegaVersion([string]$Root) {
    $info = Get-Content -LiteralPath (Join-Path $Root 'version.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($info.product -ne 'Cega Company' -or $info.schemaVersion -ne 1 -or $info.version -notmatch '^\d+\.\d{2,}(\.\d+)?$') { throw 'Invalid Cega Company version.json.' }
    if ($info.repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$' -or $info.assetName -ne 'CegaCompany-Lite.zip') { throw 'Invalid GitHub release configuration.' }
    return $info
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
    [IO.File]::WriteAllText($temporary, ($Value | ConvertTo-Json -Depth 12), [Text.UTF8Encoding]::new($true))
    if (Test-Path -LiteralPath $Path) { [IO.File]::Replace($temporary, $Path, ($Path+'.previous')) }
    else { [IO.File]::Move($temporary, $Path) }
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
