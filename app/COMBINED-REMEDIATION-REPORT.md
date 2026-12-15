# Отчёт combined remediation

База: `76eb2de`. Игра не запускалась. Релиз не публиковался. REV-04 не выполнялся. Runtime всех карточек остаётся `WAITING_GAMEPLAY_LOGS`, пока нет архива владельца.

## NEXT-01–09

| ID | Что изменено в коде | Статус кода |
| --- | --- | --- |
| NEXT-01 | После успешной реплики снова ставится `SharedMinimumGapSeconds`. Профиль задаёт только следующий индивидуальный интервал через `AdjustVoiceInterval`. | CODE_FIXED |
| NEXT-02 | `CreatureVoiceState` читает поля Bracken, Ghost Girl, Snare Flea и Aggressive. `VoiceProfiles/Enabled` выключает новую policy. Окно пишет присутствие и попытки. | CODE_FIXED |
| NEXT-03 | `Recover` снова вызывает `CheckMainMonitor`. `DescribeFeed` только проверяет результат после привязки. | CODE_FIXED |
| NEXT-04 | Отдельные события приёмника, цели, текстуры, привязки и итога. Исключение уходит в listener как Exception. После 6 неудач пауза 30 с, ручной switch её не ждёт. | CODE_FIXED |
| NEXT-05 | Поиск шага повторяется каждые 2 с, пока клипа нет. Дверь и падение ищутся снова через 5 с. Бег не подменяется шагом: для Run клипа нет, событие `clip_missing`. | PARTIAL |
| NEXT-06 | Капсула больше не создаётся. Визуальная галлюцинация завершается `asset_missing`. | BLOCKED на модель |
| NEXT-07 | `GetProperty` проверяется на null. Discovery и ошибка чтения пишутся отдельно. | CODE_FIXED |
| NEXT-08 | `holder_missing` только если держателя нет. Иначе `catalog_missing`, `resource_missing`, `network_unassigned`, `build_failed`. | CODE_FIXED |
| NEXT-09 | Allowlist типов и полей. Steam-подобное значение не попадает в detail. Неизвестный тип не проходит ErrorsOnly. | CODE_FIXED |

## Голос и очередь

`PackPhrase` для kind=3 пишет operation id сразу после id объекта. Клиент читает его в `PlaybackOp`. Целая передача либо занимает место в очереди, либо отклоняется целиком. Насос отправляет не больше 4 пакетов за проход и пишет `Mimic.VoiceSent` только когда фрагменты этого peer ушли в транспорт.

## 32 исходные задачи

Кодовый этап закрыт для PUSH-01, PUSH-02, PUSH-03, PUSH-04, PUSH-07, FEATURE-VOICE-PROFILES, CAM-01, CAM-02, CAM-03, CAM-04, CAM-07. Частично: PUSH-05, PUSH-06, CAM-05, CAM-08, CAM-11, CAM-12, HORROR-02, HORROR-03, HORROR-07, HORROR-09, COMPAT-01, COMPAT-03. Не начаты или заблокированы: CAM-06, CAM-09, CAM-10, HORROR-04, HORROR-05 (`asset_missing`), HORROR-06, HORROR-08 (баланс не менялся), COMPAT-02.

Фикстуры: `VoicePolicy.Tests.ps1` PASS, `Diagnostics.Tests.ps1` PASS. DLL мимика, камеры, Uncanny и диагностики собраны. `VoicePolicy.Tests.ps1` добавлен в workflow Gameplay. Этот коммит в CI ещё не отправлялся.

Живой путь до SQLite и ZIP на сервере владельца этой сессией не прогонялся.
