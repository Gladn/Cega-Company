# CEGA COMPANY

Кооперативная сборка Lethal Company для Windows и Steam. В неё входят расширенный корабль, дополнительные луны и интерьеры, контракты, новые существа и офлайн-перевод интерфейса.

## Как скачать

1. Откройте [последний релиз GitHub](https://github.com/Gladn/Cega-Company/releases/latest) и скачайте **CegaCompany.zip** из раздела Assets.
2. Распакуйте архив в отдельную папку. Закройте игру и запустите `START.cmd`.
3. Выберите **2) Установить моды**. Установщик найдёт игру в библиотеках Steam или попросит указать папку с `Lethal Company.exe`.

`CegaCompany-Lite.zip` предназначен для совместимости со старыми установщиками. Недостающие пакеты скачиваются с Thunderstore при установке. Архивы исходного кода GitHub не нужны для обычной установки.

## Управление сборкой

| Пункт | Действие |
| --- | --- |
| 1 | Показывает версию сборки, версию в Steam, путь игры и ссылки на документы. |
| 2 | Устанавливает моды и пресеты. |
| 3 | Обновляет сборку из GitHub и сверяет этот README и список модов рядом с `START.cmd`. |
| 4 | Переносит моды и загрузчик в резервную папку. |
| 0 | Закрывает консоль. |

Для игры вместе используйте одну версию CEGA у хоста и участников. Перед заменой модов установщик копирует сохранения в `LethalCompany-ModBackups` рядом с игрой. Личные изменения конфигов остаются в резервной копии. Новая версия активируется после успешной установки. Подробнее о файлах, командах и проверках написано в документации ниже.

## Документация

| Раздел | Что внутри |
| --- | --- |
| [Lethal_Company_Mods.md](Lethal_Company_Mods.md) | Полный список модов с версиями и описаниями. |
| [MODS](https://github.com/Gladn/Cega-Company/blob/main/app/MODS.md) | Откуда берутся пакеты и как устроен список. |
| [CONFIGURATION](https://github.com/Gladn/Cega-Company/blob/main/app/CONFIGURATION.md) | Действующие пресеты и клавиши. |
| [COMPATIBILITY](https://github.com/Gladn/Cega-Company/blob/main/app/COMPATIBILITY.md) | Как взаимодействуют моды и какие исправления применяет CEGA. |
| [KNOWN-ISSUES](https://github.com/Gladn/Cega-Company/blob/main/app/KNOWN-ISSUES.md) | Подтверждённые ошибки и сценарии, которые ещё предстоит проверить. |
| [TESTING](https://github.com/Gladn/Cega-Company/blob/main/app/TESTING.md) | Автоматические проверки и сценарии для игрового лобби. |
| [CHANGELOG](https://github.com/Gladn/Cega-Company/blob/main/app/CHANGELOG.md) | История выпусков. |
| [LOCALIZATION](https://github.com/Gladn/Cega-Company/blob/main/app/LOCALIZATION.md) | Покрытие и устройство русского перевода. |

В основном ZIP эти документы лежат в `app`. В совместимом Lite ZIP они лежат рядом с `START.cmd`. При обновлении через пункт 3 версия с полным набором документов хранится в `.cega/releases`. Если GitHub недоступен, текущий установщик продолжает работать.
