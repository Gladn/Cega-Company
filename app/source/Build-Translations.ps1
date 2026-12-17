param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$source=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'translations/ru.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$map=[Collections.Generic.SortedDictionary[string,string]]::new([StringComparer]::Ordinal)
foreach ($pair in $source.translations.PSObject.Properties) {
    if (!$pair.Name.Trim() -or $pair.Name.Contains('=') -or $pair.Value -notmatch '[А-Яа-яЁё]') { throw "Invalid translation: $($pair.Name)" }
    $map[$pair.Name]=[string]$pair.Value
    if ($pair.Name.Length -le 48 -and $pair.Name -notmatch '[<>\r\n]') {
        $map[$pair.Name.ToUpperInvariant()]=([string]$pair.Value).ToUpperInvariant()
        $title=[Globalization.CultureInfo]::InvariantCulture.TextInfo.ToTitleCase($pair.Name.ToLowerInvariant())
        if (!$map.ContainsKey($title)) { $map[$title]=[string]$pair.Value }
    }
}
$labels=@('Value','Total','Price','Profit quota','Deadline','Days left','Risk level','Weather','Rank','Experience','Reward','Penalty','Contract','Objective','Progress','Time remaining','Current moon','Destination','Weight','Health','Stamina','Research','Duration','Effect','Yield','Level','Scrap collected','Scrap value','Total value','Total scrap','Notes','Cause of death')
foreach ($label in $labels) {
    foreach ($variant in @($label,$label.ToUpperInvariant(),[Globalization.CultureInfo]::InvariantCulture.TextInfo.ToTitleCase($label.ToLowerInvariant()))) {
        if ($map.ContainsKey($variant)) { $map[$variant+':']=$map[$variant]+':' }
    }
}
# Main-menu Credits means authors; the colon form is the currency header.
$map['extension ladder']='Выдвижная лестница'
$map['Credits:']='Кредиты:'
$map['CREDITS:']='КРЕДИТЫ:'
# Landing text keeps the weather name's own capitals, so it is not the uppercase of "Weather:".
foreach ($weather in @{
    'Clear'='ясно'; 'Rainy'='дождь'; 'Stormy'='гроза'; 'Foggy'='туман'; 'Flooded'='наводнение'; 'Eclipsed'='затмение'
    'DustClouds'='пыльная буря'; 'None'='нет'; 'Snowfall'='снегопад'; 'Blizzard'='метель'; 'SolarFlare'='солнечная вспышка'
    'ToxicSmog'='токсичный смог'; 'Heatwave'='жара'; 'BloodMoon'='кровавая луна'; 'Blood Moon'='кровавая луна'
    'MajoraMoon'='луна Маджоры'; 'Majora Moon'='луна Маджоры'; 'Gusty'='сильный ветер'; 'Infested'='заражение'
    'AcidRain'='кислотный дождь'; 'Acid Rain'='кислотный дождь'
}.GetEnumerator()) { $map['WEATHER: '+$weather.Key]='ПОГОДА: '+$weather.Value }
$map['POPULATION: Abandoned']='НАСЕЛЕНИЕ: никого'
$lines=[Collections.Generic.List[string]]::new()
$lines.Add('// CEGA COMPANY Russian Text '+$source.version+' — original offline translations')
foreach ($pair in $map.GetEnumerator()) {
    $key=$pair.Key.Replace('\','\\').Replace("`r",'\r').Replace("`n",'\n')
    $value=$pair.Value.Replace('\','\\').Replace("`r",'\r').Replace("`n",'\n')
    $lines.Add($key+'='+$value)
}
$rules=@(
    @('(?i)^Disable speaker[ \t]*:[ \t]*(\[[^\]\r\n]+\])$','Отключить динамик: $1'),
    @('(?i)^Enable speaker[ \t]*:[ \t]*(\[[^\]\r\n]+\])$','Включить динамик: $1'),
    @('(?i)^Toggle lights?[ \t]*:[ \t]*(\[[^\]\r\n]+\])$','Переключить свет: $1'),
    @('(?i)^Turn on lights?[ \t]*:[ \t]*(\[[^\]\r\n]+\])$','Включить свет: $1'),
    @('(?i)^Turn off lights?[ \t]*:[ \t]*(\[[^\]\r\n]+\])$','Выключить свет: $1'),
    @('(?i)^Start game[ \t]*:[ \t]*(\[[^\]\r\n]+\])$','Начать игру : $1'),
    @('(?i)^Power:[ \t]*(\d+)[ \t]*/[ \t]*(\d+)$','Энергия: $1 / $2'),
    @('(?i)^Hazard level:[ \t]*(\S+)$','РИСК: $1'),
    @('(?i)^Days on the job:[ \t]*(\d+)$','Дней отработано: $1'),
    @('(?i)^Scrap value collected:[ \t]*(\d+)$','Стоимость собранного лома: $1'),
    @('(?i)^Deaths:[ \t]*(\d+)$','Смертей: $1'),
    @('(?i)^Steps taken:[ \t]*(\d+)$','Шагов пройдено: $1'),
    @('(?i)^Exit[ \t]*:[ \t]*(\[[^\]\r\n]+\])\s*:\s*(\[[^\]]+\])$','Войти : $1'),
    @('(?i)^Grab\s*:\s*(\[[^\]]+\])$','Взять : $1'),
    @('(?i)^Drop\s*:\s*(\[[^\]]+\])$','Бросить : $1'),
    @('(?i)^Drop\s+(.+?)\s*:\s*(\[[^\]]+\])$','Бросить $1 : $2'),
    @('(?i)^Swing Axe\s*:\s*(\[[^\]]+\])$','Взмах : $1'),
    @('(?i)^File\s+(\d+)\?$','Файл $1?'),
    @('(?i)^File\s+(\d+)$','Файл $1'),
    @('(?i)^\[\s*Confirm\s*\]$','[ Подтвердить ]'),
    @('(?i)^\[\s*Back\s*\]$','[ Назад ]'),
    @('(?i)^Days:\s*(\d+)$','Дней: $1'),
    @('(?i)^Quota:\s*(.+)$','Квота: $1'),
    @('(?i)^Press\s+(.+?)\s+to talk\.?$','Говорить: $1'),
    @('(?i)^(.+?) started the ship\.$','$1 запустил корабль.'),
    @('(?i)^Autopilot discovered new constellation:\s*(.*)$','Автопилот открыл новое созвездие: $1'),
    @('(?i)^Quota Discovery granted constellation:\s*(.*)$','За квоту открыто созвездие: $1'),
    @('(?i)^(.+?) granted constellation:\s*(.*)$','$1 открыл созвездие: $2'),
    @('(?i)^DETONATION\s*[|:]\s*(.*)$','ДЕТОНАЦИЯ : $1'),
    @('(?i)^Price:\s*(\$.+)$','Цена: $1'),
    @('(?i)^Buying at\s+(.+)$','Скупка: $1'),
    @('(?i)^The Company is buying your goods at\s+(.+)$','Компания покупает добычу по курсу $1'),
    @('(?i)^The Company is buying at\s+(.+)$','Компания покупает по курсу $1'),
    @('(?i)^Wall(\d+)$','Стена $1'),
    @('(?i)^\x3d{5,}\s*(.+?)\s+Routing Matrix\s*\x3d{5,}$','========== Маршруты: $1 =========='),
    @('(?i)^>?\s*Route to System\s+\$(\d+)\s+(.+)$','> Маршрут в систему $$$1 $2'),
    @('(?i)^Default Moon:\s*(.+)$','Луна по умолчанию: $1'),
    @('(?i)^Distance:\s*\[Unknown\]$','Расстояние: [неизвестно]'),
    @('(?i)^Distance:\s*(.+)$','Расстояние: $1'),
    @('(?i)^Current Constellation:\s*(.+)$','Текущее созвездие: $1'),
    @('(?i)^Page\s+\[(.+?)\]\s*<\s*(\d+)/(\d+)\s*>\s*\[(.+?)\]$','Страница [$1] < $2/$3 > [$4]'),
    @('(?i)^Next\s+\[(.+?)\]\s*/\s*Previous\s+\[(.+?)\]$','Дальше [$1] / Назад [$2]'),
    @('(?i)^Select\s+\[(.+?)\]\s*/\s*Exit\s+\[(.+?)\]$','Выбор [$1] / Выход [$2]'),
    @('(?i)^Ordered\s+(?:the\s+)?(.+?)!\s*Your new balance is\s+(.+)\.$','Заказано: $1. Новый баланс: $2.'),
    @('(?i)^Ordered\s+(.+?)\.\s*Your new balance is\s+(.+)\.$','Заказано $1. Новый баланс: $2.'),
    @('(?i)^You have requested to order\s+(.+)$','Запрос на покупку: $1'),
    @('(?i)^Total cost of items?:\s*(.+)$','Итого: $1'),
    @('(?i)^Amount:\s*(.+)$','Количество: $1'),
    @('(?i)^Happy\s+(.+)\.$','Сегодня: $1.'),
    @('(?i)^Type "help" for a list of commands\.$','Введите Help, чтобы увидеть команды.'),
    @('(?i)^Use\s*:\s*(\[[^\]]+\])$','Использовать : $1'),
    @('(?i)^Open door\s*:\s*(\[[^\]]+\])$','Открыть дверь : $1'),
    @('(?i)^Close door\s*:\s*(\[[^\]]+\])$','Закрыть дверь : $1'),
    @('(?i)^Use door\s*:\s*(\[[^\]]+\])$','Открыть/закрыть дверь : $1'),
    @('(?i)^Climb\s*:\s*(\[[^\]]+\])$','Залезть : $1'),
    @('(?i)^Use\s+ladder\s*:\s*(\[[^\]]+\])$','Залезть : $1'),
    @('(?i)^Pop up ladder\s*:\s*(\[[^\]]+\])$','Выдвинуть лестницу : $1'),
    @('(?i)^Access terminal\s*:\s*(\[[^\]]+\])$','Открыть терминал : $1'),
    @('(?i)^Inspect\s*:\s*(\[[^\]]+\])$','Осмотреть : $1'),
    @('(?i)^Turn page\s*:\s*(\[[^\]]+\])$','Листать : $1'),
    @('(?i)^Walk\s*:\s*(\[[^\]]+\])$','Идти : $1'),
    @('(?i)^Sprint\s*:\s*(\[[^\]]+\])$','Бежать : $1'),
    @('(?i)^Scan\s*:\s*(\[[^\]]+\])$','Сканировать : $1'),
    @('(?i)^Emote Menu\s*:\s*(\[[^\]]+\])$','Меню эмоций : $1'),
    @('(?i)^Random Emote\s*:\s*(\[[^\]]+\])$','Случайная эмоция : $1'),
    @('(?i)^Confirm:\s*(\[[^\]]+\])\s*\|\s*Rotate:\s*(\[[^\]]+\])\s*\|\s*Store:\s*(\[[^\]]+\])$','Подтвердить: $1 | Поворот: $2 | Убрать: $3'),
    @('(?i)^Free Rotate:\s*Hold\s*(\[[^\]]+\])\s*\|\s*CCW:\s*Hold\s*(\[[^\]]+\])$','Свободный поворот: удерживайте $1 | Против часовой: удерживайте $2'),
    @('(?i)^Free Rotate:\s*Hold\s*(\[[^\]]+\])$','Свободный поворот: удерживайте $1'),
    @('(?i)^CCW:\s*Hold\s*(\[[^\]]+\])$','Против часовой: удерживайте $1'),
    @('(?i)^Spectating:\s*(.+)$','Наблюдение: $1'),
    @('(?i)^(\d+) days? left$','Дней осталось: $1'),
    @('(?i)^Days left:\s*(\d+)$','Дней осталось: $1'),
    @('(?i)^(\d+) days?$','Дней: $1'),
    @('(?i)^Credits:\s*(.+)$','Кредиты: $1'),
    @('(?i)^Risk level:\s*(.+)$','Уровень опасности: $1'),
    @('(?i)^Value:\s*(.+)$','Стоимость: $1'),
    @('(?i)^Weight:\s*(.+)$','Вес: $1'),
    @('(?i)^Reward:\s*(.+)$','Награда: $1'),
    @('(?i)^Penalty:\s*(.+)$','Штраф: $1'),
    @('(?i)^Trap and contain (\d+) specimens$','Поймайте особей: $1'),
    @('(?i)^Load \$(\d+)/\$(\d+) scrap into the chamber$','Загрузите лут в камеру: $$$1 / $$$2'),
    @('(?i)^Entering the atmosphere\s*(?:\.{3}|…)$','Вход в атмосферу...'),
    @('(?i)^Celestial body:[ \t]*(.+)$','Луна: $1'),
    @('(?i)^(.+?) joined the ship\.$','$1 на борту.'),
    @('(?i)^// Vanilla EXP:[ \t]*(\d+)$','// Опыт в игре: $1'),
    @('(?i)^(<color\x3D[^>]+>)?(\d+) EXP(</color>)?$','$1$2 ОПЫТ$3'),
    @('(?i)^([+-])\$(\d+)[ \t]+credits$','$1$2 кр.'),
    @('(?i)^>?\s*\$?(\d[\d,]*) scrap delivered\.?$','Сдано лома: $1'),
    @('(?i)^>?\s*\$?(\d[\d,]*) scrap found\.?$','Найдено лома: $1'),
    @('(?i)^Passed\s+(\S+)\s+and collected\s+\$?(\d[\d,]*)\.?$','Оценка $1, собрано $2 кр.'),
    @('(?i)^Notes:\s*\$?(\d[\d,]*)\s+scrap delivered\s+Passed\s+(\S+)\s+and collected\s+\$?(\d[\d,]*)\.?$','Сдано лома: $1. Оценка $2, собрано $3 кр.'),
    @('(?i)^([+-]\d+)[ \t]+credits$','$1 кр.'),
    @('(?i)^GRADE:\s*([A-Z])\s*$','ОЦЕНКА: $1'),
    @('(?i)^Show Poltergeist Controls\s*[;:]\s*(\[[^\]]+\])\s*$','Управление полтергейстом: $1'),
    @('(?i)^Hide Poltergeist Controls\s*[;:]\s*(\[[^\]]+\])\s*$','Скрыть управление: $1'),
    @('(?i)^Switch Spectate Mode\s*[;:]\s*(\[[^\]]+\])\s*$','Режим наблюдения: $1'),
    @('(?i)^Increase Speed\s*[;:]\s*(\[[^\]]+\])\s*$','Быстрее: $1'),
    @('(?i)^Decrease Speed\s*[;:]\s*(\[[^\]]+\])\s*$','Медленнее: $1'),
    @('(?i)^Up\s*[;:]\s*(\[[^\]]+\])\s*$','Вверх: $1'),
    @('(?i)^Down\s*[;:]\s*(\[[^\]]+\])\s*$','Вниз: $1'),
    @('(?i)^Lock Altitude\s*[;:]\s*(\[[^\]]+\])\s*$','Высота: $1'),
    @('(?i)^Toggle Ghost Light\s*[;:]\s*(\[[^\]]+\])\s*$','Свет призрака: $1'),
    @('(?i)^Manifest\s*[;:]\s*(\[[^\]]+\])\s*\(Cost:\s*([^)]+)\)\s*$','Проявиться: $1 (Цена: $2)'),
    @('(?i)^Play Audio\s*[;:]\s*(\[[^\]]+\])\s*\(Cost:\s*([^)]+)\)\s*$','Звук: $1 (Цена: $2)')
)
foreach ($rule in $rules) { [regex]::new($rule[0]) | Out-Null; $lines.Add('r:"'+$rule[0]+'"='+$rule[1]) }
# Split line-oriented UI blocks into exact dictionary lookups. Bounded by engine recursion.
$lines.Add('sr:"^([^\r\n]+)\r?\n([\s\S]+)$"=$1\n$2')
$folder=Join-Path $ReleaseRoot 'extras/BepInEx/config/Translation/ru/Text'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
[IO.File]::WriteAllLines((Join-Path $folder 'CegaCompany.txt'),$lines,[Text.UTF8Encoding]::new($false))
$report=[ordered]@{version=$source.version;sourcePairs=@($source.translations.PSObject.Properties).Count;literalEntries=$map.Count;regexRules=$rules.Count;splitterRules=1}
[IO.File]::WriteAllText((Join-Path $ReleaseRoot 'extras/BepInEx/config/cega-russian-text.json'),($report|ConvertTo-Json),[Text.UTF8Encoding]::new($false))
Write-Host "Russian dictionary: $($report.sourcePairs) original pairs, $($map.Count) literal entries, $($rules.Count) regex rules."
,'Выход : $1'),
    @('(?i)^Enter\s*:\s*(\[[^\]]+\])$','Войти : $1'),
    @('(?i)^Grab\s*:\s*(\[[^\]]+\])$','Взять : $1'),
    @('(?i)^Drop\s*:\s*(\[[^\]]+\])$','Бросить : $1'),
    @('(?i)^Drop\s+(.+?)\s*:\s*(\[[^\]]+\])$','Бросить $1 : $2'),
    @('(?i)^Swing Axe\s*:\s*(\[[^\]]+\])$','Взмах : $1'),
    @('(?i)^File\s+(\d+)\?$','Файл $1?'),
    @('(?i)^File\s+(\d+)$','Файл $1'),
    @('(?i)^\[\s*Confirm\s*\]$','[ Подтвердить ]'),
    @('(?i)^\[\s*Back\s*\]$','[ Назад ]'),
    @('(?i)^Days:\s*(\d+)$','Дней: $1'),
    @('(?i)^Quota:\s*(.+)$','Квота: $1'),
    @('(?i)^Press\s+(.+?)\s+to talk\.?$','Говорить: $1'),
    @('(?i)^(.+?) started the ship\.$','$1 запустил корабль.'),
    @('(?i)^Autopilot discovered new constellation:\s*(.*)$','Автопилот открыл новое созвездие: $1'),
    @('(?i)^Quota Discovery granted constellation:\s*(.*)$','За квоту открыто созвездие: $1'),
    @('(?i)^(.+?) granted constellation:\s*(.*)$','$1 открыл созвездие: $2'),
    @('(?i)^DETONATION\s*[|:]\s*(.*)$','ДЕТОНАЦИЯ : $1'),
    @('(?i)^Price:\s*(\$.+)$','Цена: $1'),
    @('(?i)^Buying at\s+(.+)$','Скупка: $1'),
    @('(?i)^The Company is buying your goods at\s+(.+)$','Компания покупает добычу по курсу $1'),
    @('(?i)^The Company is buying at\s+(.+)$','Компания покупает по курсу $1'),
    @('(?i)^Wall(\d+)$','Стена $1'),
    @('(?i)^\x3d{5,}\s*(.+?)\s+Routing Matrix\s*\x3d{5,}$','========== Маршруты: $1 =========='),
    @('(?i)^>?\s*Route to System\s+\$(\d+)\s+(.+)$','> Маршрут в систему $$$1 $2'),
    @('(?i)^Default Moon:\s*(.+)$','Луна по умолчанию: $1'),
    @('(?i)^Distance:\s*\[Unknown\]$','Расстояние: [неизвестно]'),
    @('(?i)^Distance:\s*(.+)$','Расстояние: $1'),
    @('(?i)^Current Constellation:\s*(.+)$','Текущее созвездие: $1'),
    @('(?i)^Page\s+\[(.+?)\]\s*<\s*(\d+)/(\d+)\s*>\s*\[(.+?)\]$','Страница [$1] < $2/$3 > [$4]'),
    @('(?i)^Next\s+\[(.+?)\]\s*/\s*Previous\s+\[(.+?)\]$','Дальше [$1] / Назад [$2]'),
    @('(?i)^Select\s+\[(.+?)\]\s*/\s*Exit\s+\[(.+?)\]$','Выбор [$1] / Выход [$2]'),
    @('(?i)^Ordered\s+(?:the\s+)?(.+?)!\s*Your new balance is\s+(.+)\.$','Заказано: $1. Новый баланс: $2.'),
    @('(?i)^Ordered\s+(.+?)\.\s*Your new balance is\s+(.+)\.$','Заказано $1. Новый баланс: $2.'),
    @('(?i)^You have requested to order\s+(.+)$','Запрос на покупку: $1'),
    @('(?i)^Total cost of items?:\s*(.+)$','Итого: $1'),
    @('(?i)^Amount:\s*(.+)$','Количество: $1'),
    @('(?i)^Happy\s+(.+)\.$','Сегодня: $1.'),
    @('(?i)^Type "help" for a list of commands\.$','Введите Help, чтобы увидеть команды.'),
    @('(?i)^Use\s*:\s*(\[[^\]]+\])$','Использовать : $1'),
    @('(?i)^Open door\s*:\s*(\[[^\]]+\])$','Открыть дверь : $1'),
    @('(?i)^Close door\s*:\s*(\[[^\]]+\])$','Закрыть дверь : $1'),
    @('(?i)^Use door\s*:\s*(\[[^\]]+\])$','Открыть/закрыть дверь : $1'),
    @('(?i)^Climb\s*:\s*(\[[^\]]+\])$','Залезть : $1'),
    @('(?i)^Use\s+ladder\s*:\s*(\[[^\]]+\])$','Залезть : $1'),
    @('(?i)^Pop up ladder\s*:\s*(\[[^\]]+\])$','Выдвинуть лестницу : $1'),
    @('(?i)^Access terminal\s*:\s*(\[[^\]]+\])$','Открыть терминал : $1'),
    @('(?i)^Inspect\s*:\s*(\[[^\]]+\])$','Осмотреть : $1'),
    @('(?i)^Turn page\s*:\s*(\[[^\]]+\])$','Листать : $1'),
    @('(?i)^Walk\s*:\s*(\[[^\]]+\])$','Идти : $1'),
    @('(?i)^Sprint\s*:\s*(\[[^\]]+\])$','Бежать : $1'),
    @('(?i)^Scan\s*:\s*(\[[^\]]+\])$','Сканировать : $1'),
    @('(?i)^Emote Menu\s*:\s*(\[[^\]]+\])$','Меню эмоций : $1'),
    @('(?i)^Random Emote\s*:\s*(\[[^\]]+\])$','Случайная эмоция : $1'),
    @('(?i)^Confirm:\s*(\[[^\]]+\])\s*\|\s*Rotate:\s*(\[[^\]]+\])\s*\|\s*Store:\s*(\[[^\]]+\])$','Подтвердить: $1 | Поворот: $2 | Убрать: $3'),
    @('(?i)^Free Rotate:\s*Hold\s*(\[[^\]]+\])\s*\|\s*CCW:\s*Hold\s*(\[[^\]]+\])$','Свободный поворот: удерживайте $1 | Против часовой: удерживайте $2'),
    @('(?i)^Free Rotate:\s*Hold\s*(\[[^\]]+\])$','Свободный поворот: удерживайте $1'),
    @('(?i)^CCW:\s*Hold\s*(\[[^\]]+\])$','Против часовой: удерживайте $1'),
    @('(?i)^Spectating:\s*(.+)$','Наблюдение: $1'),
    @('(?i)^(\d+) days? left$','Дней осталось: $1'),
    @('(?i)^Days left:\s*(\d+)$','Дней осталось: $1'),
    @('(?i)^(\d+) days?$','Дней: $1'),
    @('(?i)^Credits:\s*(.+)$','Кредиты: $1'),
    @('(?i)^Risk level:\s*(.+)$','Уровень опасности: $1'),
    @('(?i)^Value:\s*(.+)$','Стоимость: $1'),
    @('(?i)^Weight:\s*(.+)$','Вес: $1'),
    @('(?i)^Reward:\s*(.+)$','Награда: $1'),
    @('(?i)^Penalty:\s*(.+)$','Штраф: $1'),
    @('(?i)^Trap and contain (\d+) specimens$','Поймайте особей: $1'),
    @('(?i)^Load \$(\d+)/\$(\d+) scrap into the chamber$','Загрузите лут в камеру: $$$1 / $$$2'),
    @('(?i)^Entering the atmosphere\s*(?:\.{3}|…)$','Вход в атмосферу...'),
    @('(?i)^Celestial body:[ \t]*(.+)$','Луна: $1'),
    @('(?i)^(.+?) joined the ship\.$','$1 на борту.'),
    @('(?i)^// Vanilla EXP:[ \t]*(\d+)$','// Опыт в игре: $1'),
    @('(?i)^(<color\x3D[^>]+>)?(\d+) EXP(</color>)?$','$1$2 ОПЫТ$3'),
    @('(?i)^([+-])\$(\d+)[ \t]+credits$','$1$2 кр.'),
    @('(?i)^>?\s*\$?(\d[\d,]*) scrap delivered\.?$','Сдано лома: $1'),
    @('(?i)^>?\s*\$?(\d[\d,]*) scrap found\.?$','Найдено лома: $1'),
    @('(?i)^Passed\s+(\S+)\s+and collected\s+\$?(\d[\d,]*)\.?$','Оценка $1, собрано $2 кр.'),
    @('(?i)^Notes:\s*\$?(\d[\d,]*)\s+scrap delivered\s+Passed\s+(\S+)\s+and collected\s+\$?(\d[\d,]*)\.?$','Сдано лома: $1. Оценка $2, собрано $3 кр.'),
    @('(?i)^([+-]\d+)[ \t]+credits$','$1 кр.'),
    @('(?i)^GRADE:\s*([A-Z])\s*$','ОЦЕНКА: $1'),
    @('(?i)^Show Poltergeist Controls\s*[;:]\s*(\[[^\]]+\])\s*$','Управление полтергейстом: $1'),
    @('(?i)^Hide Poltergeist Controls\s*[;:]\s*(\[[^\]]+\])\s*$','Скрыть управление: $1'),
    @('(?i)^Switch Spectate Mode\s*[;:]\s*(\[[^\]]+\])\s*$','Режим наблюдения: $1'),
    @('(?i)^Increase Speed\s*[;:]\s*(\[[^\]]+\])\s*$','Быстрее: $1'),
    @('(?i)^Decrease Speed\s*[;:]\s*(\[[^\]]+\])\s*$','Медленнее: $1'),
    @('(?i)^Up\s*[;:]\s*(\[[^\]]+\])\s*$','Вверх: $1'),
    @('(?i)^Down\s*[;:]\s*(\[[^\]]+\])\s*$','Вниз: $1'),
    @('(?i)^Lock Altitude\s*[;:]\s*(\[[^\]]+\])\s*$','Высота: $1'),
    @('(?i)^Toggle Ghost Light\s*[;:]\s*(\[[^\]]+\])\s*$','Свет призрака: $1'),
    @('(?i)^Manifest\s*[;:]\s*(\[[^\]]+\])\s*\(Cost:\s*([^)]+)\)\s*$','Проявиться: $1 (Цена: $2)'),
    @('(?i)^Play Audio\s*[;:]\s*(\[[^\]]+\])\s*\(Cost:\s*([^)]+)\)\s*$','Звук: $1 (Цена: $2)')
)
foreach ($rule in $rules) { [regex]::new($rule[0]) | Out-Null; $lines.Add('r:"'+$rule[0]+'"='+$rule[1]) }
# Split line-oriented UI blocks into exact dictionary lookups. Bounded by engine recursion.
$lines.Add('sr:"^([^\r\n]+)\r?\n([\s\S]+)$"=$1\n$2')
$folder=Join-Path $ReleaseRoot 'extras/BepInEx/config/Translation/ru/Text'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
[IO.File]::WriteAllLines((Join-Path $folder 'CegaCompany.txt'),$lines,[Text.UTF8Encoding]::new($false))
$report=[ordered]@{version=$source.version;sourcePairs=@($source.translations.PSObject.Properties).Count;literalEntries=$map.Count;regexRules=$rules.Count;splitterRules=1}
[IO.File]::WriteAllText((Join-Path $ReleaseRoot 'extras/BepInEx/config/cega-russian-text.json'),($report|ConvertTo-Json),[Text.UTF8Encoding]::new($false))
Write-Host "Russian dictionary: $($report.sourcePairs) original pairs, $($map.Count) literal entries, $($rules.Count) regex rules."
