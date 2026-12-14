# Состав сборки

Полный список с версиями и русскими описаниями называется **Lethal_Company_Mods.md**. Он лежит рядом со `START.cmd` в `CegaCompany.zip`. При обновлении установщик сверяет его с активным релизом.

- [mods.txt](mods.txt) содержит явно выбранные пакеты. Среди них бывают игровые моды и источники контента.
- [MODS-LOCK.txt](MODS-LOCK.txt) фиксирует полный набор скачиваемых версий и дополнительных пакетов.
- [extras](extras/) содержит локальные плагины CEGA, пресеты, русский словарь и отдельно упакованные ресурсы.
- [mod-descriptions.json](source/mod-descriptions.json) хранит описания. [Update-ModList.ps1](source/Update-ModList.ps1) собирает из них и файлов состава список релиза.

Пакет Minecraft используется как источник музыкальных файлов для фонового плеера CEGA. Boombox Controller управляет бумбоксом отдельно. Из Y4NGZContent в сборку входит голосовой ресурс Stranger для Contracted. XUnity.AutoTranslator входит в состав и применяет собственный русский словарь CEGA офлайн.

Текущие настройки описаны в [CONFIGURATION](CONFIGURATION.md), ограничения и пересечения модов — в [COMPATIBILITY](COMPATIBILITY.md) и [KNOWN-ISSUES](KNOWN-ISSUES.md).
