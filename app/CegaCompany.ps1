param(
    [ValidateSet('Menu','Install','InstallViaApi','Remove','Update','Check','Integrity','Diagnose','Rollback','SelectVersion','ClearCache','SelfTest')][string]$Action='Menu',
    [string]$GamePath,
    [string]$AppHome,
    [switch]$SkipStartupCheck
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$root=$PSScriptRoot
. (Join-Path $root 'Common.ps1')
if (!$AppHome) {
    $AppHome=$root
    # Older clean-layout launchers could store their active release under app/.cega.
    if (!(Test-Path -LiteralPath (Join-Path $root '.cega/active.json') -PathType Leaf)) {
        $AppHome=Get-CegaPublicHome $root
    }
}
$AppHome=[IO.Path]::GetFullPath($AppHome).TrimEnd('\')
. (Join-Path $root 'AutoInstall.ps1')
. (Join-Path $root 'Remove.ps1')
. (Join-Path $root 'Update.ps1')
. (Join-Path $root 'source/DiagnosticsConsent.ps1')
. (Join-Path $root 'source/PackageCache.ps1')

function Start-CegaConsole([string]$ReleaseRoot, [string]$ApplicationHome, [string]$Mode, [string]$Game) {
    $arguments=@('-NoLogo','-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path (Get-CegaPayloadRoot $ReleaseRoot) 'CegaCompany.ps1'),'-Action',$Mode,'-AppHome',$ApplicationHome)
    if ($Game) { $arguments+=@('-GamePath',$Game) }
    if ($SkipStartupCheck) { $arguments+='-SkipStartupCheck' }
    & powershell.exe @arguments | Out-Host
    return $LASTEXITCODE
}

function Show-CegaEngine([string]$ReleaseRoot) {
    $enginePath = Join-Path $ReleaseRoot 'source\engine.json'
    $installerVersion = '0.3.0'
    if (Test-Path -LiteralPath $enginePath -PathType Leaf) {
        $engine = Get-Content -LiteralPath $enginePath -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($engine.installerVersion) { $installerVersion = [string]$engine.installerVersion }
    }
    $cli = Join-Path $ReleaseRoot 'installer\CEGA.Cli.exe'
    $download = if ($env:CEGA_POWERSHELL_ONLY -ne '1' -and (Test-Path -LiteralPath $cli -PathType Leaf)) { 'C#' } else { 'PowerShell' }
    $mode = if ($download -eq 'C#') { 'Hybrid' } else { 'PowerShell' }
    Write-Host "Installer Engine : $mode"
    Write-Host "Installer Version: $installerVersion"
    if ($download -eq 'C#') { Write-Host 'Runtime          : .NET 10, отдельный каталог, не внутри архива сборки' }
    else { Write-Host 'Runtime          : не используется, скачивание на PowerShell' }
    Write-Host "Download Engine  : $download"
    Write-Host 'Install Engine   : PowerShell'
}

function Show-CegaInformation {
    $documentRoot=Get-CegaPublicHome $AppHome
    $packages=@(Get-Content -LiteralPath (Join-Path $root 'MODS-LOCK.txt') | Where-Object { $_.Trim() })
    $catalog=Get-Content -LiteralPath (Join-Path $root 'source/mod-descriptions.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Host ''
    Write-Host '===== ИНФОРМАЦИЯ =====' -ForegroundColor Cyan
    Write-Host "Cega Company: $($config.version)"
    Write-Host ('Установленная сборка: '+(Get-CegaInstalledVersion $game))
    Write-Host "Последняя версия GitHub: $updateStatus"
    if ($game) { Write-Host "Папка игры: $game" }
    else { Write-Host 'Папка игры: не найдена; её можно указать при установке.' }
    Write-Host "Состав: $($packages.Count) пакетов Thunderstore, $(@($catalog.localPlugins).Count) локальных плагина CEGA."
    Show-CegaPackageCacheStatus
    Write-Host ('Список модов: '+(Join-Path $documentRoot 'Lethal_Company_Mods.md'))
    Write-Host ('Инструкция: '+(Join-Path $documentRoot 'README.md'))
    Write-Host ('Что нового: '+(Join-Path $root 'CHANGELOG.md'))
    Write-Host ('Релизы: https://github.com/'+$config.repository+'/releases')
    Write-Host ''
    Show-CegaFolders
}

function Read-CegaMenuChoice([string[]]$Lines) {
    foreach ($line in @($Lines)) { [Console]::Out.WriteLine([string]$line) }
    [Console]::Out.WriteLine()
    [Console]::Out.Write('Выберите пункт: ')
    [Console]::Out.Flush()
    $answer = [Console]::In.ReadLine()
    if ($null -eq $answer) { return '' }
    return $answer.Trim()
}

function Show-CegaFolders {
    Write-Host 'Папки. Строку можно вставить в адресную строку Проводника:'
    Write-Host 'Записи мимиков: %LOCALAPPDATA%\CEGA Company\Voices\clips'
    Write-Host 'Сохранения и Player.log: %USERPROFILE%\AppData\LocalLow\ZeekerssRBLX\Lethal Company'
    Write-Host ('Моды и LogOutput.log: ' + $(if ($game) { Join-Path $game 'BepInEx' } else { 'папка игры\BepInEx' }))
}

try {
    Set-CegaReleaseVisibility $root
    if ($AppHome -ine $root) { Set-CegaReleaseVisibility $AppHome }
    $activeRelease=Get-CegaActiveRelease $AppHome $root
    $active=Get-CegaPayloadRoot $activeRelease
    if ($active -ine $root) { exit (Start-CegaConsole $active $AppHome $Action $GamePath) }
    if (Test-Path -LiteralPath (Get-CegaChildPath $AppHome '.cega/active.json') -PathType Leaf) {
        try { Sync-CegaPublicDocuments $AppHome $activeRelease }
        catch { Write-Warning ('Не удалось обновить файлы рядом со START.cmd: '+$_.Exception.Message) }
    }
    $config=Get-CegaVersion $root
    if ($Action -eq 'SelfTest') {
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Build.ps1') -SelfTestOnly
        exit $LASTEXITCODE
    }
    $latest=$null; $updateStatus='не проверена'
    if (!$SkipStartupCheck) {
        try { $latest=Get-CegaLatestRelease $config; $updateStatus=$latest.Version }
        catch { $updateStatus='недоступна (нет сети, лимит GitHub или релиз ещё не опубликован)' }
    }
    $game=$null
    try { $game=Find-LethalCompany $GamePath } catch { if ($Action -notin @('Menu','Update','Check','Integrity','Diagnose','ClearCache')) { throw }; Write-Warning $_.Exception.Message }
    if ($Action -eq 'Check') {
        Write-Host "Cega Company: $($config.version)"
        Write-Host ('Установлена: '+(Get-CegaInstalledVersion $game))
        Write-Host "GitHub: $updateStatus"
        exit 0
    }
    while ($true) {
        if ($Action -eq 'Menu') {
            Write-Host ''
            Write-Host '===== CEGA COMPANY =====' -ForegroundColor Cyan
            Show-CegaEngine $root
            Write-Host "Версия установщика: $($config.version)"
            Write-Host ('Установленная сборка: '+(Get-CegaInstalledVersion $game))
            Write-Host "Последняя версия GitHub: $updateStatus"
            if ($game) { Write-Host "Игра: $game" }
            Write-Host ''
            Show-CegaFolders
            Write-Host ''
            $choice=Read-CegaMenuChoice @(
                '1. Информация',
                '2. Установить моды',
                '3. Обновить сборку',
                '4. Проверить целостность',
                '5. Диагностика',
                '6. Откатить обновление',
                '7. Очистить кеш',
                '8. Удалить моды',
                '9. Включить или выключить отправку логов',
                '10. Выбрать версию',
                '0. Выход'
            )
            if ($choice -eq '0') { break }
            $operation=switch($choice) {
                '1' {'Info'} '2' {'Install'} '3' {'Update'} '4' {'Integrity'}
                '5' {'Diagnose'} '6' {'Rollback'} '7' {'ClearCache'} '8' {'Remove'} '9' {'DiagnosticsUpload'} '10' {'SelectVersion'}
                default {''}
            }
            if (!$operation) { Write-Host 'Введите номер пункта или 0.'; continue }
        } else { $operation=$Action }
        try {
            if ($operation -eq 'DiagnosticsUpload') {
                Write-Host ''
                Write-Host 'Отправка диагностических логов в CEGA API'
                $setting = Read-CegaMenuChoice @(
                    '1. Включить логирование',
                    '2. Выключить отправку',
                    '3. Назад'
                )
                if ($setting -in @('1','2')) {
                    if ($setting -eq '1') {
                        Write-Host 'В API будут отправляться ошибки, состояние катки и отчёты статистики хоста.'
                    }
                    Set-CegaDiagnosticsUpload ($setting -eq '1') $game
                    if ($setting -eq '1') { Write-Host 'ГОТОВО: отправка логов включена.' -ForegroundColor Green }
                    else { Write-Host 'ГОТОВО: отправка логов выключена.' -ForegroundColor Green }
                }
                continue
            }
            if ($operation -eq 'Install' -and $Action -eq 'Menu') {
                Write-Host ''
                Write-Host 'Установка модов'
                switch (Read-CegaMenuChoice @(
                    '1. Thunderstore.io',
                    '2. CEGA API',
                    '3. Назад'
                )) {
                    '1' { $operation='Install' }
                    '2' { $operation='InstallViaApi' }
                    default { $operation='' }
                }
                if (!$operation) { continue }
            }
            if ($operation -eq 'Update') {
                $next=Install-CegaUpdate $AppHome $root
                Show-CegaPackageCacheStatus
                if ($next -and $next -ine $root -and $Action -eq 'Menu') { exit (Start-CegaConsole $next $AppHome $Action $game) }
                if ($Action -ne 'Menu') { exit 0 }
                continue
            }
            if ($operation -eq 'Info') { Show-CegaInformation; if ($Action -ne 'Menu') { exit 0 }; continue }
            if ($operation -eq 'Integrity') {
                $ok=Show-CegaIntegrity $AppHome $root $game
                if ($Action -ne 'Menu') { exit $(if ($ok) { 0 } else { 1 }) }
                continue
            }
            if ($operation -eq 'Diagnose') {
                Write-CegaDiagnostics $AppHome $root $game $updateStatus | Out-Null
                if ($Action -ne 'Menu') { exit 0 }
                continue
            }
            if ($operation -eq 'ClearCache') {
                if ($Action -eq 'Menu') {
                    $answer=Read-Host 'Удалить скачанные пакеты и игровой кеш бандлов? да/нет'
                    if ($answer -ne 'да') { Write-Host 'Отменено.'; continue }
                }
                if ($game) { Assert-GameClosed $game }
                Clear-CegaCache $AppHome $game | Out-Null
                if ($Action -ne 'Menu') { exit 0 }
                continue
            }
            if (!$game) {
                $candidate=Read-Host 'Укажите папку с Lethal Company.exe'
                $game=Find-LethalCompany $candidate
            }
            Assert-GameClosed $game
            switch ($operation) {
                {$_ -in @('Install','InstallViaApi')} {
                    $cache=Get-CegaChildPath $AppHome 'package-cache'
                    New-Item -ItemType Directory -Path $cache -Force | Out-Null
                    Invoke-CegaReleaseInstall $root $game $cache -UseCegaPackageCache:($operation -eq 'InstallViaApi')
                }
                'Remove' { Remove-CegaMods $game | Out-Null }
                'Rollback' {
                    $preview=Get-CegaRollbackRelease $AppHome $root
                    if (!$preview) { Write-Host 'Предыдущей сборки рядом с установщиком нет. Откатывать нечего.'; continue }
                    if ($Action -eq 'Menu') {
                        $answer=Read-Host ('Откатить установщик на {0} и заново поставить моды? да/нет' -f $preview.VersionText)
                        if ($answer -ne 'да') { Write-Host 'Отменено.'; continue }
                    }
                    $next=Restore-CegaRelease $AppHome $root $game $preview
                    if ($next -and ([IO.Path]::GetFullPath($next).TrimEnd('\') -ine [IO.Path]::GetFullPath($root).TrimEnd('\'))) {
                        exit (Start-CegaConsole $next $AppHome $Action $game)
                    }
                }
                'SelectVersion' {
                    $published = @(Get-CegaPublishedReleases $config)
                    if ($published.Count -lt 1) { Write-Host 'Опубликованных сборок не найдено.'; continue }
                    $shown = @($published | Select-Object -First 30)
                    $lines = New-Object System.Collections.Generic.List[string]
                    $lines.Add('===== ВЕРСИИ =====')
                    $lines.Add('Текущая: ' + $config.version)
                    $lines.Add('Диагностика API принимает только последнюю опубликованную сборку.')
                    for ($i = 0; $i -lt $shown.Count; $i++) {
                        $item = $shown[$i]
                        $mark = ''
                        if ($item.Version -eq [string]$config.version) { $mark = 'текущая' }
                        if (Find-CegaStoredRelease $AppHome $item.Version $config.repository) {
                            if ($mark) { $mark += ', уже скачана' } else { $mark = 'уже скачана' }
                        }
                        $suffix = ''
                        if ($mark) { $suffix = '  ' + $mark }
                        $lines.Add(('{0}. {1}{2}' -f ($i + 1), $item.Version, $suffix))
                    }
                    if ($published.Count -gt $shown.Count) { $lines.Add('Показаны 30 последних опубликованных сборок.') }
                    $lines.Add('0. Назад')
                    $pick = Read-CegaMenuChoice $lines.ToArray()
                    if ($pick -eq '0' -or $pick -eq '') { continue }
                    $number = 0
                    if (![int]::TryParse($pick, [ref]$number) -or $number -lt 1 -or $number -gt $shown.Count) {
                        Write-Host 'Введите номер сборки или 0.'
                        continue
                    }
                    $chosen = $shown[$number - 1]
                    if ($chosen.Version -eq [string]$config.version) { Write-Host 'Эта сборка уже запущена.'; continue }
                    if ($Action -eq 'Menu') {
                        $answer = Read-Host ('Переключить на {0} и заново поставить моды? да/нет' -f $chosen.Version)
                        if ($answer -ne 'да') { Write-Host 'Отменено.'; continue }
                    }
                    $stored = Find-CegaStoredRelease $AppHome $chosen.Version $config.repository
                    $verified = $false
                    if ($stored) {
                        try { Test-CegaReleaseFiles $stored.ReleaseRoot $chosen.Version $config.repository | Out-Null; $verified = $true }
                        catch { $verified = $false }
                    }
                    if ($verified) {
                        $candidate = [pscustomobject]@{ ReleaseRoot = $stored.ReleaseRoot; VersionText = $chosen.Version; Relative = $stored.Relative }
                    } else {
                        Write-Host ('Скачивание и проверка ' + $chosen.Version + '...') -ForegroundColor Cyan
                        $received = Receive-CegaRelease $AppHome $chosen $config.repository
                        $candidate = [pscustomobject]@{ ReleaseRoot = $received.Root; VersionText = $chosen.Version; Relative = $received.Relative }
                    }
                    $next = Restore-CegaRelease $AppHome $root $game $candidate ('ГОТОВО: выбрана сборка ' + $chosen.Version + '. Моды поставлены заново.')
                    if ($next -and ([IO.Path]::GetFullPath($next).TrimEnd('\') -ine [IO.Path]::GetFullPath($root).TrimEnd('\'))) {
                        exit (Start-CegaConsole $next $AppHome $Action $game)
                    }
                }
            }
            if ($Action -ne 'Menu') { exit 0 }
        } catch {
            Write-Host ('НЕ ГОТОВО: '+$_.Exception.Message) -ForegroundColor Red
            if ($Action -ne 'Menu') { exit 1 }
        } finally {
            Set-CegaReleaseVisibility $root
            if ($AppHome -ine $root) { Set-CegaReleaseVisibility $AppHome }
        }
    }
    exit 0
} catch { Write-Host ('НЕ ГОТОВО: '+$_.Exception.Message) -ForegroundColor Red; exit 1 }
