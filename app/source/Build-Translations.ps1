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
$map['Credits:']='Кредиты:'
$map['CREDITS:']='КРЕДИТЫ:'
$lines=[Collections.Generic.List[string]]::new()
$lines.Add('// CEGA COMPANY Russian Text '+$source.version+' — original offline translations')
foreach ($pair in $map.GetEnumerator()) {
    $key=$pair.Key.Replace('\','\\').Replace("`r",'\r').Replace("`n",'\n')
    $value=$pair.Value.Replace('\','\\').Replace("`r",'\r').Replace("`n",'\n')
    $lines.Add($key+'='+$value)
}
$rules=@(
    @('(?i)^Grab\s*:\s*(\[[^\]]+\])$','Взять : $1'),
    @('(?i)^Drop\s*:\s*(\[[^\]]+\])$','Бросить : $1'),
    @('(?i)^Drop\s+(.+?)\s*:\s*(\[[^\]]+\])$','Бросить $1 : $2'),
    @('(?i)^Swing Axe\s*:\s*(\[[^\]]+\])$','Взмах : $1'),
    @('(?i)^File\s+(\d+)\?$','Файл $1?'),
    @('(?i)^Press\s+(\[[^\]]+\]|\S+)\s+to talk$','Говорить: $1'),
    @('(?i)^Use\s*:\s*(\[[^\]]+\])$','Использовать : $1'),
    @('(?i)^Open door\s*:\s*(\[[^\]]+\])$','Открыть дверь : $1'),
    @('(?i)^Close door\s*:\s*(\[[^\]]+\])$','Закрыть дверь : $1'),
    @('(?i)^Use door\s*:\s*(\[[^\]]+\])$','Открыть/закрыть дверь : $1'),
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
    @('(?i)^(?:PROFIT[ \t]+QUOTA|PROFIT\r?\nQUOTA):(?<break>\r?\n)[ \t]*(?<earned>[^\r\n/]+?)[ \t]*/(?<gap>[ \t]*(?:\r?\n[ \t]*)?)(?:QUOTA:[ \t]*)?(?<target>[^\r\n]+)$','КВОТА:${break}${earned} /${gap}${target}'),
    @('(?i)^// Vanilla EXP:[ \t]*(\d+)$','// Опыт в игре: $1'),
    @('(?i)^(<color\x3D[^>]+>)?(\d+) EXP(</color>)?$','$1$2 ОПЫТ$3'),
    @('(?i)^([+-])\$(\d+)[ \t]+credits$','$1$2 кр.'),
    @('(?i)^>?\s*\$?(\d[\d,]*) scrap delivered\.?$','Сдано лома: $1'),
    @('(?i)^>?\s*\$?(\d[\d,]*) scrap found\.?$','Найдено лома: $1'),
    @('(?i)^Passed\s+(\S+)\s+and collected\s+\$?(\d[\d,]*)\.?$','Оценка $1, собрано $2 кр.'),
    @('(?i)^Notes:\s*\$?(\d[\d,]*)\s+scrap delivered\s+Passed\s+(\S+)\s+and collected\s+\$?(\d[\d,]*)\.?$','Сдано лома: $1. Оценка $2, собрано $3 кр.'),
    @('(?i)^([+-]\d+)[ \t]+credits$','$1 кр.')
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
