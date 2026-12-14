function Remove-CegaMods([string]$Target) {
    Assert-GameClosed $Target
    if (!(Test-Path -LiteralPath (Join-Path $Target 'Lethal Company.exe') -PathType Leaf)) { throw 'Game executable missing.' }
    $parent=Split-Path -Parent $Target
    $backupRoot=Join-Path $parent 'LethalCompany-ModBackups'
    $backup=Join-Path $backupRoot ('uninstall-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8))
    Assert-DirectChild $backupRoot $parent
    Assert-DirectChild $backup $backupRoot
    $names=@('BepInEx','winhttp.dll','doorstop_config.ini','CegaCompany-install.json')
    foreach ($path in @($Target,$parent,$backupRoot)+@($names|ForEach-Object {Join-Path $Target $_})) {
        if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Refusing link/junction: $path" }
    }
    $existing=@($names|Where-Object {Test-Path -LiteralPath (Join-Path $Target $_)})
    if (!$existing.Count) { Write-Host 'Моды уже удалены.'; return $null }
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    $moved=New-Object 'System.Collections.Generic.List[string]'
    try {
        foreach ($name in $existing) {
            Move-Item -LiteralPath (Join-Path $Target $name) -Destination (Join-Path $backup $name) -ErrorAction Stop
            $moved.Add($name)
        }
    } catch {
        $failure=$_
        foreach ($name in $moved) { Move-Item -LiteralPath (Join-Path $backup $name) -Destination (Join-Path $Target $name) -ErrorAction Stop }
        throw $failure
    }
    Write-Host "ГОТОВО: моды удалены из игры. Резервная копия: $backup" -ForegroundColor Green
    Write-Host 'Сохранения игры и рабочий кеш ресурсов оставлены на месте. Рядом с игрой остаются две последние копии.'
    Remove-CegaOldChildren $backupRoot '*' 2
    return $backup
}
