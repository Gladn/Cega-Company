param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
function Assert-True($Value,[string]$Message) { if (!$Value) { throw $Message } }
$bep=Join-Path $ReleaseRoot 'BepInEx'
$report=Get-Content -LiteralPath (Join-Path $bep 'config/cega-russian-text.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$dictionary=Get-Content -LiteralPath (Join-Path $bep 'config/Translation/ru/Text/CegaCompany.txt') -Encoding UTF8
$source=Get-Content -LiteralPath (Join-Path $ReleaseRoot 'source/translations/ru.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Assert-True ($report.sourcePairs -eq @($source.translations.PSObject.Properties).Count) 'Stale translation count.'
$keys=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$literalCount=0; $regexCount=0
foreach($line in $dictionary) {
    if (!$line -or $line.StartsWith('//')) { continue }
    $split=$line.IndexOf('=')
    Assert-True ($split -gt 0) 'Invalid dictionary entry.'
    $key=$line.Substring(0,$split);$value=$line.Substring($split+1)
    Assert-True ($keys.Add($key)) "Duplicate dictionary key: $key"
    if($key.StartsWith('r:"')) { [regex]::new($key.Substring(3,$key.Length-4))|Out-Null; $regexCount++ }
    elseif(!$key.StartsWith('sr:"')) { Assert-True ($value -match '[А-Яа-яЁё]') "Untranslated value: $key"; $literalCount++ }
}
Assert-True ($literalCount -eq $report.literalEntries -and $regexCount -eq $report.regexRules) 'Compiled dictionary count mismatch.'
foreach ($label in @('> Host', '> Join a crew', '> Join LAN session', '> Settings', '> Credits', '> Quit', '> LethalConfig',
        'Fines', 'FINES', 'Launch mode:', 'Launch mode', '> Online', '> LAN', '(Recommended)', '> Resume', '> Invite friends', 'Full-Timer',
        'CONDITIONS: Arid. Thick haze, worsened by industrial artifacts.', 'Weather: Clear', 'Population: Abandoned', 'Conditions: Arid. Thick haze, worsened by industrial artifacts.',
        'POPULATION: Abandoned\nCONDITIONS: Arid. Thick haze, worsened by industrial artifacts.\nFAUNA: Dominated by a few species.')) {
    Assert-True ($keys.Contains($label)) "Missing menu label: $label"
}
$font = (Resolve-Path (Join-Path $bep 'plugins/CEGARussianFont/CEGARussianFont.dll')).ProviderPath
$fontAssembly = [Reflection.Assembly]::LoadFile($font)
$scanGuardType = $fontAssembly.GetType('CEGACompany.ScanTextGuard', $true)
Assert-True ($null -ne $scanGuardType.GetMethod('IgnoreTotalValueText', [Reflection.BindingFlags]'Static,NonPublic')) 'Scan total value translator guard is missing.'
$format = $fontAssembly.GetType('CEGACompany.ContractTextFormatting', $true)
$binding = [Reflection.BindingFlags]'Static,NonPublic'
$lookup = [Func[string,string]] {
    param($phrase)
    $entry = $source.translations.PSObject.Properties[$phrase]
    if ($null -ne $entry) { return [string]$entry.Value }
    return $phrase
}
$objective = $format.GetMethod('TranslateObjective', $binding).Invoke($null, @('Cut the wires · SERIAL · 3:07', $lookup))
Assert-True ($objective -ceq 'Перережьте провода · СЕРИЙНЫЙ НОМЕР · 3:07') 'Contract objective lost its timer or serial label.'
$notes = $format.GetMethod('NormalizePerformanceNotes', $binding)
$cleaned = [string]$notes.Invoke($null, @("Notes:`nNotes: `$127 scrap delivered Passed GO and collected `$200."))
Assert-True ($cleaned -ceq "Примечания:`nСдано лома: 127`nОценка GO, собрано 200 кр.") 'Repeated notes header stayed on the performance report.'
$title = $format.GetMethod('TranslateReportTitle', $binding)
$reportTitle = [Func[string,string]] { param($phrase) if ($phrase -ceq 'PAYLOAD HAUL') { 'ПЕРЕВОЗКА ГРУЗА' } elseif ($phrase -ceq 'FAILURE') { 'ПРОВАЛ' } else { $phrase } }
Assert-True ([string]$title.Invoke($null, @('PAYLOAD HAUL · FAILURE', $reportTitle)) -ceq 'ПЕРЕВОЗКА ГРУЗА · ПРОВАЛ') 'Contract report title was not translated.'
$terminal = $format.GetMethod('TranslateTerminal', $binding)
$list = $terminal.Invoke($null, @("CONTRACTS`nContract: Extraction — 21 Offense`n", $lookup))
Assert-True ($list.Contains('Контракт: Эвакуация — 21 Offense')) 'Contract list changed or failed to translate the assignment.'
$rich = $terminal.Invoke($null, @("CONTRACT: <color=#00D7E6>[Defusal]</color>`nlookup <serial>", $lookup))
Assert-True ($rich.Contains('<color=#00D7E6>[Обезвреживание]</color>') -and $rich.EndsWith('lookup <serial>')) 'Contract tags or command syntax changed.'
foreach($sample in @(@('Exit : [E]','Выход : [E]'),@('exit:[F]','Выход : [F]'),@('EXIT : [LeftShift]','Выход : [LeftShift]'),@('Grab : [E]','Взять : [E]'),@('3 days left','Дней осталось: 3'),@('Risk level: S','Уровень опасности: S'),@('Spectating: Alice','Наблюдение: Alice'),
    @('Trap and contain 3 specimens','Поймайте особей: 3'), @('Load $15/$90 scrap into the chamber','Загрузите лут в камеру: $15 / $90'),
    @('Use door : [F]','Открыть/закрыть дверь : [F]'),
    @('Climb : [E]','Залезть : [E]'),
    @('Climb : [LMB]','Залезть : [LMB]'),
    @('use Ladder : [E]','Залезть : [E]'),
    @('Pop up ladder : [RMB]','Выдвинуть лестницу : [RMB]'),
    @('Access terminal : [E]','Открыть терминал : [E]'),
    @('Inspect: [Z]','Осмотреть : [Z]'),
    @('Turn page : [Q/E]','Листать : [Q/E]'),
    @('Walk : [W/A/S/D]','Идти : [W/A/S/D]'),
    @('Sprint: [Shift]','Бежать : [Shift]'),
    @('Scan : [RMB]','Сканировать : [RMB]'),
    @('Emote Menu : [`]','Меню эмоций : [`]'),
    @('Random Emote : [M]','Случайная эмоция : [M]'),
    @('Confirm: [B]   |   Rotate: [K]   |   Store: [X]','Подтвердить: [B] | Поворот: [K] | Убрать: [X]'),
    @('Free Rotate: Hold [LeftAlt] | CCW: Hold [LeftShift]','Свободный поворот: удерживайте [LeftAlt] | Против часовой: удерживайте [LeftShift]'), @('Drop V-type engine : [G]','Бросить V-type engine : [G]'),
    @('Swing Axe : [LMB]','Взмах : [LMB]'), @('File 2?','Файл 2?'), @('Press [V] to talk','Говорить: [V]'), @('Press " to talk.','Говорить: "'), @('Glad started the ship.','Glad запустил корабль.'), @('DETONATION : 01:00','ДЕТОНАЦИЯ : 01:00'), @('Price: $35','Цена: $35'), @('Wall13','Стена 13'), @('Quota Discovery granted constellation: DeepSpace','За квоту открыто созвездие: DeepSpace'), @('> Route to System $0 Frontier','> Маршрут в систему $0 Frontier'),
    @('Change: Smile','Сменить: Smile'),
    @('Change : Custom Suit','Сменить: Custom Suit'),
    @('Open : [E]','Открыть : [E]'),
    @('Close: [F]','Закрыть : [F]'),
    @('Use lever : [E]','Использовать рычаг : [E]'),
    @('Use lever: [F]','Использовать рычаг : [F]'),
    @('Start ship : [E]','Взлететь : [E]'),
    @('Start ship: [F]','Взлететь : [F]'),
    @('Land ship : [E]','Приземлиться : [E]'),
    @('Land ship: [F]','Приземлиться : [F]'),
    @('Power button : [Q]','Вкл./выкл. : [Q]'),
    @('Power button: [F]','Вкл./выкл. : [F]'),
    @('Send voice : [LMB]','Говорить : [LMB]'),
    @('Send voice: [V]','Говорить : [V]'),
    @('Use horn : [LMB]','Использовать гудок : [LMB]'),
    @('Use airhorn: [F]','Использовать гудок : [F]'),
    @('Use clown horn : [LMB]','Использовать гудок : [LMB]'),
    @('Use loud horn : [E]','Использовать гудок : [E]'),
    @('Use key: [ LMB ]','Использовать ключ : [LMB]'),
    @('Use key : [LMB]','Использовать ключ : [LMB]'),
    @('Use key: [F]','Использовать ключ : [F]'),
    @('Switch lights : [E]','Переключить свет: [E]'),
    @('Switch lights: [F]','Переключить свет: [F]'),
    @('Toggle lights : [E]','Переключить свет: [E]'),
    @('Pet cat : [LMB]','Погладить кота : [LMB]'),
    @('Pet cat: [F]','Погладить кота : [F]'),
    @('Cega was left behind.','Cega остался на планете.'),
    @('Player Two was left behind.','Player Two остался на планете.'),
    @('Glad joined the ship.','Glad на борту.'),
    @('-$20 CREDITS','-20 кр.'), @('$127 scrap delivered','Сдано лома: 127'),
    @('> $206 scrap delivered.','Сдано лома: 206'), @('Passed GO and collected $200.','Оценка GO, собрано 200 кр.'),
    @('Notes: $127 scrap delivered Passed GO and collected $200.','Сдано лома: 127. Оценка GO, собрано 200 кр.'),
    @('GRADE: F','ОЦЕНКА: F'),
    @('Show Poltergeist Controls; [H]','Управление полтергейстом: [H]'),
    @('Hide Poltergeist Controls: [H]','Скрыть управление: [H]'),
    @('Manifest; [J] (Cost: 10)','Проявиться: [J] (Цена: 10)'),
    @('1 casualties: -8%','Погибших: 1 (-8%)'),
    @('3 casualties: -60%','Погибших: 3 (-60%)'),
    @('(1 bodies recovered)','(Возвращено тел: 1)'),
    @('(0 bodies recovered)','(Возвращено тел: 0)'),
    @('DUE: $120','К ОПЛАТЕ: $120'),
    @('Celestial body: 41 Experimentation','Луна: 41 Experimentation'),
    @('<color=#ffff00>226 EXP</color>','<color=#ffff00>226 ОПЫТ</color>'), @('+160 CREDITS','+160 кр.'))) {
    $matched=$false
    foreach($line in $dictionary | Where-Object { $_.StartsWith('r:"') }) {
        $split=$line.IndexOf('=');$pattern=$line.Substring(3,$split-4)
        if([regex]::IsMatch($sample[0],$pattern)) {
            Assert-True ([regex]::Replace($sample[0],$pattern,$line.Substring($split+1)) -ceq $sample[1]) 'Dynamic translation lost a parameter.'
            $matched=$true;break
        }
    }
    Assert-True $matched 'Dynamic translation sample did not match.'
}
$interface = $fontAssembly.GetType('CEGACompany.InterfaceTextFormatting', $true)
$translateBlock = $interface.GetMethod('TranslateBlock', [Reflection.BindingFlags]'Static,NonPublic')
$formatQuotaMonitor = $interface.GetMethod('FormatQuotaMonitor', [Reflection.BindingFlags]'Static,NonPublic')
foreach ($sample in @(
    @("PROFIT QUOTA:`n`$0 / `$130","Квота`n0 / 130"),
    @("PROFIT`nQUOTA:`n`$10 /`n`$30","Квота`n10 / 30"),
    @("PROFIT`r`nQUOTA:`r`n`$10 /`r`nQUOTA: `$30","Квота`n10 / 30"),
    @("КВОТА ПО ВЫРУЧКЕ:`n`$10 /`nКВОТА ПО ВЫРУЧКЕ:`n`$30","Квота`n10 / 30"),
    @("Квота`n1,250 / 2,500","Квота`n1,250 / 2,500")
)) {
    Assert-True ([string]$formatQuotaMonitor.Invoke($null, @($sample[0])) -ceq $sample[1]) "Unexpected quota monitor format for $($sample[0])."
}
foreach ($other in @("DEADLINE:`n3 Days","VALUE:`n10 / 30","Welcome to`nWeekly challenge")) {
    Assert-True ($null -eq $formatQuotaMonitor.Invoke($null, @($other))) "Unrelated monitor text matched quota formatting."
}
$phraseLookup = [Func[string,string]] {
    param($phrase)
    if ($phrase -ceq 'Glad joined the ship.') { return 'Glad на борту.' }
    if ($phrase -ceq 'Shovel') { return 'Лопата' }
    if ($phrase -ceq 'Swing') { return 'Взмах' }
    if ($phrase -ceq 'Price: $35') { return 'Цена: $35' }
    if ($phrase -ceq '#1 Scavenger') { return 'Лучший сборщик' }
    if ($phrase -ceq 'Got caught using a mechanical keyboard.') { return 'Попался на механической клавиатуре.' }
    if ($phrase -ceq 'Cause of Death:') { return 'Причина смерти:' }
    return $phrase
}
$colored = [string]$translateBlock.Invoke($null, @('<color=#7069ff>Glad joined the ship.</color>', $phraseLookup))
Assert-True ($colored -ceq '<color=#7069ff>Glad на борту.</color>') 'Colored chat line was not translated.'
$storeRow = [string]$translateBlock.Invoke($null, @('* Shovel // Price: $35', $phraseLookup))
Assert-True ($storeRow -ceq '* Лопата (Shovel) // Цена: $35') "Store row lost the buy keyword: $storeRow"
$swingLine = [string]$translateBlock.Invoke($null, @('Swing shovel : [LMB]', $phraseLookup))
Assert-True ($swingLine -ceq 'Взмах Лопата : [LMB]') "Held item prompt was not translated: $swingLine"
$typed = [string]$translateBlock.Invoke($null, @('buy shovel', $phraseLookup))
Assert-True ($typed -ceq 'buy shovel') 'A typed terminal command was translated.'
$deathNote = [string]$translateBlock.Invoke($null, @("Cause of Death:`n* Got caught using a mechanical keyboard.`n<color=#36ff36><size=85%>* #1 Scavenger</size></color>", $phraseLookup))
Assert-True ($deathNote -ceq "Причина смерти:`n* Попался на механической клавиатуре.`n<color=#36ff36><size=85%>* Лучший сборщик</size></color>") "Expedition notes were not translated: $deathNote"
foreach ($stamp in @('ALL SCRAP LOST','CAUSE OF DEATH:','#1 Scavenger','GRADE:','WEATHER: Stormy','For a list of Emote commands.','Quit terminal : [TAB]','POPULATION: Abandoned, but for a large villa.','Displays information related with Lategame-Upgrades mod')) {
    Assert-True ($keys.Contains($stamp)) "Missing expedition label: $stamp"
}
foreach ($stamp in @('NO SURVIVORS','No Survivors','No survivors')) {
    Assert-True (!$keys.Contains($stamp)) "Excluded stamp still translated: $stamp"
}
$iniAssembly=Get-ChildItem (Join-Path $bep 'plugins/RTLC-XUnity_AutoTranslator') -Recurse -Filter ExIni.dll | Select-Object -First 1
[Reflection.Assembly]::LoadFile($iniAssembly.FullName)|Out-Null
$ini=[ExIni.IniFile]::FromFile((Join-Path $bep 'config/AutoTranslatorConfig.ini'))
[Reflection.Assembly]::LoadFile((Resolve-Path (Join-Path $bep 'core/BepInEx.dll')).ProviderPath)|Out-Null
$camera=[BepInEx.Configuration.ConfigFile]::new((Join-Path $bep 'config/Zaggy1024.OpenBodyCams.cfg'), $false)
$cameraEntries=$camera.GetType().GetProperty('OrphanedEntries', [Reflection.BindingFlags]'Instance,NonPublic').GetValue($camera)
Assert-True ($cameraEntries[[BepInEx.Configuration.ConfigDefinition]::new('Overlay','BuyAntennaText')] -ceq '<color="yellow">Камера ${price}') 'Body camera label lost the original price placeholder.'
Assert-True ($ini['Service']['Endpoint'].Value -ceq '' -and $ini['Service']['FallbackEndpoint'].Value -ceq '') 'Online translation endpoint enabled.'
Assert-True ($ini['Behaviour']['TextGetterCompatibilityMode'].Value -eq 'True') 'Original-text getter compatibility is disabled.'
Assert-True ($ini['Behaviour']['UseStaticTranslations'].Value -eq 'False') 'Foreign built-in static dictionary enabled.'
Assert-True (@(Get-ChildItem (Join-Path $bep 'plugins/RTLC-XUnity_AutoTranslator/XUnity.AutoTranslator/Translators') -Recurse -File).Count -eq 0) 'Online translation modules shipped.'
$catalog=Get-Content -LiteralPath (Join-Path $ReleaseRoot 'source/mod-descriptions.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Assert-True ($catalog.localContent[0].description.Contains([string]$report.sourcePairs) -and $catalog.localContent[0].description.Contains([string]$report.literalEntries)) 'Mod list has stale translation counts.'
Assert-True (($dictionary -join "`n").Contains("'bruteforce <ip>'") -and ($dictionary -join "`n").Contains("'demon <name>'")) 'Literal terminal commands were changed.'
$core=Get-ChildItem (Join-Path $bep 'plugins/RTLC-XUnity_AutoTranslator') -Recurse -Filter XUnity.AutoTranslator.Plugin.Core.dll | Select-Object -First 1
$probe=[Reflection.Assembly]::LoadFile($core.FullName).GetType('XUnity.AutoTranslator.Plugin.Core.HarmonyLoader').GetMethod('Load')
$probe.Invoke($null,@()) | Out-Null
Write-Host "PASS: $literalCount unique literal translations, $regexCount validated rules, dynamic parameters, actual ExIni configuration, offline modules and terminal command literals."
