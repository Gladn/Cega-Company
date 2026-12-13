param([string]$ReleaseRoot = (Split-Path -Parent $PSScriptRoot), [string]$UpdatedDate = (Get-Date -Format 'yyyy-MM-dd'))
$ErrorActionPreference = 'Stop'
$ReleaseRoot = (Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$releaseInfo = Get-Content -LiteralPath (Join-Path $ReleaseRoot 'version.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$releaseVersion = [string]$releaseInfo.version
if ($releaseVersion -notmatch '^\d+\.\d{2,}(\.\d+)?$' -or !(Test-Path -LiteralPath (Join-Path $ReleaseRoot 'Build.ps1'))) { throw 'Invalid Cega Company release.' }
$catalog = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'mod-descriptions.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$rootIds = @(Get-Content -LiteralPath (Join-Path $ReleaseRoot 'mods.txt') -Encoding UTF8 | Where-Object { $_.Trim() } | ForEach-Object { $_.Trim() })
$lockName = 'MODS-LOCK.txt'
$documentRoot=$ReleaseRoot
$lockLink=$lockName
if ((Split-Path -Leaf $ReleaseRoot) -eq 'app' -and (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $ReleaseRoot) 'START.cmd'))) {
    $documentRoot=Split-Path -Parent $ReleaseRoot
    $lockLink='app/'+$lockName
}
$ids = @(Get-Content -LiteralPath (Join-Path $ReleaseRoot $lockName) -Encoding UTF8 | Where-Object { $_.Trim() } | ForEach-Object { $_.Trim() })
if (@($ids | Select-Object -Unique).Count -ne $ids.Count) { throw 'Duplicate packages in release lock file.' }
$lines = New-Object 'System.Collections.Generic.List[string]'
function Add-Line([string]$Text = '') { $lines.Add($Text) }
function Split-Package([string]$Id) {
    if ($Id -notmatch '^([A-Za-z0-9_]+)-([A-Za-z0-9_]+)-(\d+\.\d+\.\d+)$') { throw "Invalid package ID: $Id" }
    [pscustomobject]@{ Key=($Matches[1]+'-'+$Matches[2]); Author=$Matches[1]; Name=$Matches[2]; Version=$Matches[3] }
}
$localPlugins = @($catalog.localPlugins)
$dependencies = @($ids | Where-Object { $rootIds -notcontains $_ })
Add-Line '# CEGA COMPANY / Lethal Company — список модов'
Add-Line
Add-Line "Версия сборки: **$releaseVersion Lite**. Обновлено: **$UpdatedDate**."
Add-Line
Add-Line "Основных пакетов: **$($rootIds.Count)**. Дополнительных пакетов и библиотек: **$($dependencies.Count)**. Всего пакетов Thunderstore: **$($ids.Count)**. Локальных плагинов CEGA: **$($localPlugins.Count)**. Музыкальный пакет является источником аудиоконтента для отдельного фонового плеера."
Add-Line
Add-Line $catalog.validationNote
Add-Line
Add-Line '## Основные пакеты'
Add-Line
Add-Line '| № | Мод / пакет | Версия | Что делает в этой сборке |'
Add-Line '|---:|---|---|---|'
$number = 0
foreach ($id in $rootIds) {
    if ($ids -notcontains $id) { throw "Primary package absent from resolved lock: $id" }
    $package = Split-Package $id
    $property = $catalog.packages.PSObject.Properties[$package.Key]
    if (!$property) { throw "Add a Russian description for $($package.Key) before packaging the release." }
    $entry = $property.Value
    $number++
    Add-Line "| $number | **$($entry.name)** | $($package.Version) | $($entry.description) |"
}
Add-Line
Add-Line '## Локальные плагины CEGA'
Add-Line
Add-Line '| Плагин | Версия | Что делает |'
Add-Line '|---|---|---|'
foreach ($entry in $localPlugins) {
    if (!(Test-Path -LiteralPath (Join-Path $ReleaseRoot $entry.file) -PathType Leaf)) { throw "Local plugin is missing: $($entry.file)" }
    Add-Line "| **$($entry.name)** | $($entry.version) | $($entry.description) |"
}
Add-Line
Add-Line '## Локальные пакеты текста'
Add-Line
Add-Line '| Пакет | Версия | Что делает |'
Add-Line '|---|---|---|'
foreach ($entry in @($catalog.localContent)) {
    if (!(Test-Path -LiteralPath (Join-Path $ReleaseRoot $entry.file) -PathType Leaf)) { throw "Local content is missing: $($entry.file)" }
    Add-Line "| **$($entry.name)** | $($entry.version) | $($entry.description) |"
}
Add-Line
Add-Line '## Дополнительные пакеты и зависимости'
Add-Line
Add-Line 'Библиотеки, загрузчик, патчеры и составные части основных модов. Четыре пакета лун Starlancer входят в общий набор StarlancerMoons.'
Add-Line
Add-Line '| Пакет | Версия |'
Add-Line '|---|---|'
foreach ($id in $dependencies) {
    $package = Split-Package $id
    Add-Line "| $($package.Key) | $($package.Version) |"
}
Add-Line
Add-Line '## Настройки и управление'
Add-Line
foreach ($note in $catalog.notes) { Add-Line "- $note" }
Add-Line
Add-Line '## Установка и проверка'
Add-Line
Add-Line "Распакуйте весь ZIP в новую папку, закройте игру и запустите **START.cmd**. Архив Lite не содержит кеша или музыкальных файлов: недостающие пакеты скачиваются при сборке. Предыдущие файлы модов сохраняются вне папки игры в LethalCompany-ModBackups. Сохранения игры сборщик не изменяет."
Add-Line
Add-Line "Точные идентификаторы пакетов и версии: [$lockName]($lockLink). Инструкция: [README.md](README.md)."
Add-Line
Add-Line 'Список обновляется и включается в архив при каждом следующем выпуске сборки. Версии, состав и описания сверяются с файлами этого выпуска.'
Set-Content -LiteralPath (Join-Path $documentRoot 'Lethal_Company_Mods.md') -Value $lines.ToArray() -Encoding UTF8
Write-Host "Updated Lethal_Company_Mods.md: $releaseVersion, $($rootIds.Count) primary, $($dependencies.Count) additional, $($localPlugins.Count) local."
