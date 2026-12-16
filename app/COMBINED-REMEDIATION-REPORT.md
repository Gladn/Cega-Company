# Отчёт по CEGA_COMBINED_REMEDIATION_1.113_FULL

База до правки: `25c32317af82f47e566867f1d6ec3c7cd2e4df24`. Релиз не публиковался. Игра не запускалась. REV-04 не выполнялся. Runtime везде `WAITING_GAMEPLAY_LOGS`.

Прогнанные команды, exit 0:

- `app/tests/VoicePolicy.Tests.ps1`
- `app/tests/VoiceTransfer.Tests.ps1`
- `app/tests/VoiceCodec.Tests.ps1` (вызывает `VoiceLibrary.PackPhrase` / `Unpack` / `Peek`)
- `app/tests/Uncanny.Tests.ps1`
- `app/tests/BodyCam.Tests.ps1`
- `app/tests/Diagnostics.Tests.ps1`
- `node --test test/remediation-roundtrip.test.js` в `diagnostics`
- `Build-MimicBalance.ps1`, `Build-Uncanny.ps1`, `Build-BodyCam.ps1`, `Build-Diagnostics.ps1`

Сквозной путь ND-T5 проверен на одном событии: локальный API принял batch, SQLite во временном файле сохранил `detail.operationId` и `detail.action`, ZIP архива содержит `mem-1` и не содержит `76561198000000000`. Это не прогон всех producers.

## 53 ID

| ID | Implementation | Fixture | Telemetry | Runtime | Доказательство |
|---|---|---|---|---|---|
| PUSH-01 | PARTIAL | PASS codec | PARTIAL | WAITING_GAMEPLAY_LOGS | Каждый kind=3 chunk несёт op. Цепочка selected→sent→started в одном лобби фикстурой не собрана. |
| PUSH-02 | PARTIAL | NOT_RUN на PlayOneShot | PARTIAL | WAITING_GAMEPLAY_LOGS | `Plays` увеличивается в `PlayCreatureSample` после `PlayOneShot`. |
| PUSH-03 | CODE_FIXED | PASS VoiceTransfer | PARTIAL | WAITING_GAMEPLAY_LOGS | Одна очередь. `CancelAll` в `Detach` и при потере менеджера. `CancelPeer` в `OnClientLeft`. |
| PUSH-04 | NOT_PROVEN | прежний Carry fixture не перезапускался в этой сессии | PARTIAL | WAITING_GAMEPLAY_LOGS | Этот проход не менял жизненный цикл дропа. |
| PUSH-05 | PARTIAL | PASS alias + roundtrip | PARTIAL | WAITING_GAMEPLAY_LOGS | `act` сохраняется как `action`. Не все producers сведены в один архив. |
| PUSH-06 | PARTIAL | частичные фикстуры | PARTIAL | WAITING_GAMEPLAY_LOGS | Новые типы `Horror.Started`, `Horror.Rejected`, `BodyCam.RecoveryExhausted` в allowlist. |
| PUSH-07 | PARTIAL | PASS один roundtrip | PARTIAL | WAITING_GAMEPLAY_LOGS | Сервер хранит объект detail. Игровой producer по-прежнему пишет строковые токены. |
| FEATURE-VOICE-PROFILES | PARTIAL | PASS VoicePolicy | PARTIAL | WAITING_GAMEPLAY_LOGS | Known=false без обязательных членов. Отказ Stealth при неизвестной приманке в `BeforeAttempt`. |
| CAM-01 | PARTIAL | NOT_RUN Unity feed | PARTIAL | WAITING_GAMEPLAY_LOGS | `DescribeFeed` сравнивает текстуру слота с `targetTexture`. |
| CAM-02 | NOT_PROVEN | — | — | WAITING_GAMEPLAY_LOGS | Выбор цели не переписывался. |
| CAM-03 | NOT_PROVEN | — | — | WAITING_GAMEPLAY_LOGS | Наружный монитор не переписывался. |
| CAM-04 | CODE_FIXED | PASS RecoverySeries | PARTIAL | WAITING_GAMEPLAY_LOGS | Шестой отказ → `exhausted`. `Allow` через 10000 с на той же generation возвращает false. Ручной switch разрешён. Новая generation сбрасывает серию. |
| CAM-05 | PARTIAL | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | Технический успех только при `bind=ready`. Наличие BetterMonitors само по себе больше не делает feed готовым. |
| CAM-06 | PARTIAL | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | Несовпадение текстуры даёт `texture_mismatch`, не `ready`. |
| CAM-07 | PARTIAL | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | `op=cam-N` сохраняется. Пробелы в reason по-прежнему режет SafeToken. |
| CAM-08 | NOT_PROVEN | — | — | WAITING_GAMEPLAY_LOGS | GPU readback не добавлялся. `render_not_observed` остаётся честной границей. |
| CAM-09 | CODE_FIXED | PASS политики | PARTIAL | WAITING_GAMEPLAY_LOGS | `receiver_missing` вызывает `series.Fail`. |
| CAM-10 | PARTIAL | PASS смены generation | PARTIAL | WAITING_GAMEPLAY_LOGS | Посадка и оживление увеличивают `camGeneration`. |
| CAM-11 | NOT_CHANGED | — | — | WAITING_GAMEPLAY_LOGS | 320 px / 20 FPS / 25 м не менялись. |
| CAM-12 | NOT_PROVEN | — | — | WAITING_GAMEPLAY_LOGS | Соседние карта и внешняя камера отдельно не фикстурились. |
| HORROR-01 | PARTIAL | PASS NaN | PARTIAL | WAITING_GAMEPLAY_LOGS | Страх читается из поля `fearLevel` типа FearOverhauled, не из `StartOfRound.fearLevel`. Шкала 0–1 не доказана метаданными. |
| HORROR-02 | PARTIAL | PASS SequenceCount | NOT_RUN в Unity | WAITING_GAMEPLAY_LOGS | `CacheStep` берёт `PlayerControllerB.footstepSFX`. Шаг — 4 импульса / 0.6 с, бег — 5 / 0.28 с. |
| HORROR-03 | PARTIAL | NOT_RUN клипов | PARTIAL | WAITING_GAMEPLAY_LOGS | Дверь, падение, фонарь, рация, лестница, лом (`Shovel.hitSFX`) и `breathingSFX` обновляются до выбора. Лом больше не берётся из `dropSFX`. |
| HORROR-04 | CODE_FIXED | PASS PickReady | PARTIAL | WAITING_GAMEPLAY_LOGS | Неготовый id не попадает в выбор. Пустой пул пишет `Horror.Rejected reason=no_candidate` и ждёт `FailureWait`, не успешный `Gap`. |
| HORROR-05 | PARTIAL | PASS PhantomRules.Legal в прежнем тесте | PARTIAL | WAITING_GAMEPLAY_LOGS | Визуал — пустой объект, `MeshFilter` и `MeshRenderer`. Collider или NavMeshAgent на копии отменяют показ. Капсула не возвращалась. |
| HORROR-06 | PARTIAL | PASS Normalize NaN | PARTIAL | WAITING_GAMEPLAY_LOGS | Ошибка чтения не подставляет 0. Валидный 0 по-прежнему возможен только после успешного чтения float. |
| HORROR-07 | PARTIAL | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | `UncannyPlugin.Lease` отдаёт 1/0/-1 для того же instance id. Голос спрашивает его через `BaitBridge`. |
| HORROR-08 | NOT_CHANGED | PASS прежних порогов | — | WAITING_GAMEPLAY_LOGS | Веса 75/25 и интервалы 45/25/15/8 не менялись. |
| HORROR-09 | PARTIAL | PASS FailureWait | PARTIAL | WAITING_GAMEPLAY_LOGS | Отказ не присваивает `nextHorror`. |
| COMPAT-01 | PARTIAL | PASS policy | PARTIAL | WAITING_GAMEPLAY_LOGS | Адаптер кеширует `FieldInfo` по типу и имени. |
| COMPAT-02 | NOT_PROVEN | — | — | WAITING_GAMEPLAY_LOGS | Полный аудит совместимости сборки в этом проходе не повторялся. |
| COMPAT-03 | NOT_PROVEN | — | — | WAITING_GAMEPLAY_LOGS | То же. |
| NEXT-01 | PARTIAL | PASS Span 400 | NOT_RUN hook | WAITING_GAMEPLAY_LOGS | `AdjustVoiceInterval` вызывает `VoiceProfile.Delay(EnemyAI)`, профиль включён. `Span` зажимает min в 5–300 до сравнения с max. |
| NEXT-02 | PARTIAL | PASS missing member | PARTIAL | WAITING_GAMEPLAY_LOGS | `VoicePolicy.Read` требует маску присутствия. |
| NEXT-03 | PARTIAL | NOT_RUN монитора | PARTIAL | WAITING_GAMEPLAY_LOGS | `CheckMainMonitor` по-прежнему вызывается до `DescribeFeed`. |
| NEXT-04 | PARTIAL | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | Отдельные `TextureStatus` и `BindingResult` остаются. Успех больше не выводится из строки `ready` без слота. |
| NEXT-05 | PARTIAL | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | Повторный поиск шагов раз в 2 с сохранён и направлен на `footstepSFX`. |
| NEXT-06 | PARTIAL | — | PARTIAL | WAITING_GAMEPLAY_LOGS | Капсула не восстановлена. Категория без mesh пишет `unsupported_asset` и не стартует. |
| NEXT-07 | PARTIAL | PASS NaN | PARTIAL | WAITING_GAMEPLAY_LOGS | `GetProperty` по-прежнему проверяется. Чтение страха отделено от факта загрузки типа. |
| NEXT-08 | NOT_PROVEN | — | PARTIAL | WAITING_GAMEPLAY_LOGS | Причины лута не расширялись в этом проходе. |
| NEXT-09 | PARTIAL | PASS roundtrip одного события | PARTIAL | WAITING_GAMEPLAY_LOGS | Контракт сервера принимает объект detail. Игровой JSON остаётся набором строк. |
| NEW-01 | PARTIAL | PASS T1 для Bracken без членов | PARTIAL | WAITING_GAMEPLAY_LOGS | Константы `baitPlaying=false` в `BeforeAttempt` нет. Неизвестный lease для Stealth даёт `bait_state_unknown` и сдвигает `NextAttempt`. |
| NEW-02 | PARTIAL | PASS clamp и legacy | NOT_RUN двух мобов на часах | WAITING_GAMEPLAY_LOGS | Профили выключены — индивидуальный `NextAttempt` не блокирует. Отказ ставит следующий индивидуальный интервал. |
| NEW-03 | PARTIAL | NOT_RUN счётчиков Plays | PARTIAL | WAITING_GAMEPLAY_LOGS | `SampleTaken` больше не увеличивает `Plays`. Окно по всем видам без речи не добавлено. |
| NEW-04 | CODE_FIXED | PASS N04-T1 и усечение/legacy | PARTIAL | WAITING_GAMEPLAY_LOGS | Общий `VoiceWire` для записи и проверки. `Unpack` читает PCM kind=3 с offset 24 и сверяет op на каждом фрагменте. |
| NEW-05 | CODE_FIXED | PASS отмена peer, отказ send, новая передача | PARTIAL | WAITING_GAMEPLAY_LOGS | Три очереди удалены. Повторный `Shutdown` идёт через `Detach` → `CancelAll`. |
| NEW-06 | PARTIAL | PASS два op одной фразы | PARTIAL | WAITING_GAMEPLAY_LOGS | Ключ kind=3 строится из operation id, не из GUID фразы. `object_not_ready` и tombstone лобби фикстурой не покрыты. |
| NEW-07 | PARTIAL | PASS границы 256 | PARTIAL | WAITING_GAMEPLAY_LOGS | Допуск целиком. `VoiceQueued` только после успешного `Admit`. Отдельный тест byte budget и TTL 8 с не добавлялся. Deadline в очереди есть. |
| NEW-08 | PARTIAL | NOT_RUN ложных текстур | PARTIAL | WAITING_GAMEPLAY_LOGS | Правила readback в `DescribeFeed`. Юнит-тест рендера Unity не запускался. |
| NEW-09 | CODE_FIXED | PASS N09 на `RecoverySeries` | PARTIAL | WAITING_GAMEPLAY_LOGS | `Recover` вызывает эту политику, включая ранний `receiver_missing`. |
| NEW-10 | PARTIAL | PASS чисел серии | NOT_RUN слышимости | WAITING_GAMEPLAY_LOGS | Источник шагов подтверждён строкой `footstepSFX` в Assembly-CSharp. Визуальные категории различимы источником mesh: игрок, враг, предмет. Пока mesh нет, категория не готова и не рисуется. |
| NEW-11 | CODE_FIXED | PASS PickReady и FailureWait | PARTIAL | WAITING_GAMEPLAY_LOGS | `ConsiderHorror` использует маску и не двигает успешный cooldown при отказе. |
| NEW-12 | PARTIAL | PASS NaN и прежний Blend | NOT_RUN живого мода | WAITING_GAMEPLAY_LOGS | В DLL FearOverhauled есть `fearLevel`, в InsanityMod есть `get_Insanity`. Код ищет эти члены. Соответствие HUD не заявлено. |

## Матрица сценариев части E

Исторические 91 идентификатор частей A–D в этом проходе заново не нумеровались и не исполнялись пакетом. Ниже только именованные проверки E. `PASS` стоит только там, где утверждение есть в запущенной фикстуре.

| Тест | Результат | Куда смотреть |
|---|---|---|
| N01-T1 | PASS | `VoicePolicy.Read` без маски членов → `Known=false` |
| N01-T2 | PARTIAL | Bracken/Ghost/Flea в `VoicePolicy.Harness`. Остальные типы не подставлялись. |
| N01-T3 | NOT_RUN | Lease в production есть, фикстура его не вызывает. |
| N01-T4 | PARTIAL | Legacy interval и Silent gap. Повторная reflection не измерялась. |
| N02-T1 | NOT_RUN | Два существа на виртуальных часах. |
| N02-T2 | NOT_RUN | Вызов Harmony hook. |
| N02-T3 | PASS | min 400 зажимается в 300. |
| N02-T4 | NOT_RUN | Смена generation и shared gap. |
| N03-T1 | NOT_RUN | Exposure по видам. |
| N03-T2 | NOT_RUN | Selected без PlayOneShot. |
| N03-T3 | NOT_RUN | Мост playback. |
| N03-T4 | NOT_RUN | Окна и overflow. |
| N04-T1 | PASS | `VoiceCodec.Harness` два op, 3000 сэмплов. |
| N04-T2 | PASS | Усечённый пакет и version 1 kind 3 не `Peek.Ok`. |
| N04-T3 | PARTIAL | Legacy отклонён. Два клиента в лобби не поднимались. |
| N04-T4 | NOT_RUN | Неверный отправитель и stale generation. |
| N05-T1 | PARTIAL | Отмена и новая передача на той же очереди. NGO reconnect нет. |
| N05-T2 | NOT_RUN | Двойной Shutdown как процесс. `CancelAll` в `Detach` есть в коде. |
| N05-T3 | PASS | `CancelPeer` снимает одну передачу из двух. |
| N05-T4 | PASS | `Send=false` не оставляет transfer в очереди. |
| N06-T1 | PASS | Одна фраза, op 7 и op 8, разные ключи. |
| N06-T2 | NOT_RUN | Повтор полной доставки и tombstone. |
| N06-T3 | NOT_RUN | Поздний объект. |
| N06-T4 | NOT_RUN | `PlayShared` отказ. Метод в коде уже возвращает reason. |
| N07-T1 | PASS | 256 фрагментов сверх одного уже занятого слота → `queue_full`, части не добавляются. |
| N07-T2 | NOT_RUN | Fanout 3 peer. |
| N07-T3 | NOT_RUN | Смесь полки и playback под медленным насосом. |
| N07-T4 | PARTIAL | Ложный send покрыт. Повтор соединения нет. |
| N07-T5 | NOT_RUN | Receive после send. |
| N08-T1…T6 | NOT_RUN | Нет Unity-камеры в фикстуре. |
| N09-T1 | PASS | Шесть `Fail`, затем `Allow` далеко в будущем false. |
| N09-T2 | NOT_RUN | Появление receiver до и после TTL. |
| N09-T3 | PASS | `Allow(..., manual: true)` во время exhaustion. |
| N09-T4 | PASS | Новая generation снова `Allow`. |
| N09-T5 | NOT_RUN | Повторная потеря той же камеры. |
| N10-T1 | NOT_RUN | Поздний клип. |
| N10-T2 | PASS | Числа серии Run и Footsteps различаются. Вызовы `Play` не считались. |
| N10-T3 | NOT_RUN | Таблица 10 клипов в рантайме. |
| N10-T4 | NOT_RUN | Состав объекта в Unity. |
| N10-T5 | NOT_RUN | Две аренды. |
| N10-T6 | NOT_RUN | Одна категория без ресурса при живой другой. |
| N11-T1 | PASS | При готовых только шагах и intensity 0.9 выбор — Footsteps. |
| N11-T2 | NOT_RUN | 120 тиков. |
| N11-T3 | NOT_RUN | Потеря ресурса после выбора. |
| N11-T4 | PASS | `FailureWait(3)=15`, `Gap(4)=8`. |
| N11-T5 | NOT_RUN | Полный seed по 16 id при Off/On. |
| N12-T1 | PARTIAL | Blend и Normalize. Живые моды не загружались. |
| N12-T2 | PASS | NaN → отрицательный Normalize, то есть unknown. |
| N12-T3 | NOT_RUN | Позднее восстановление getter. |
| N12-T4 | NOT_RUN | Хост 0 и guard Fear. |
| N12-T5 | NOT_RUN | Окна средних значений. |
| NB-T1…T5 | NOT_RUN | Цепочка бабуина в этом проходе не расширялась. |
| NC-T1…T5 | NOT_RUN | Carry lifecycle не расширялся. |
| NM-T1…T5 | PARTIAL | Прежний тест хоста 0 и удержания донора остаётся. `action=pause` проходит парсер. |
| NT-T1…T4 | NOT_RUN | Сеть приманки не фикстурилась. `Lease` добавлен в production. |
| ND-T1 | PARTIAL | Allowlist пополнен. Полная схема всех producers нет. |
| ND-T2 | PASS | Steam-подобный id вырезан в detail roundtrip. |
| ND-T3 | NOT_RUN | Off и отзыв согласия в этом тесте. |
| ND-T4 | NOT_RUN | Dedup нескольких op. |
| ND-T5 | PASS | API, файл SQLite, ZIP. Один event. |
| ND-T6 | NOT_RUN | Недоступный сервер и повторная отправка. |

Итого по этой таблице: часть проверок PASS, часть PARTIAL, остальные NOT_RUN. Складывать их в «172 пройденных» нельзя. Исходные 91 сценария сюда не добавлены вторым списком без повторного запуска.

## Что остаётся до игрового архива

Журнал должен показать version 2 и один `op` на всех фрагментах, `Mimic.VoiceQueued` только для допущенных peer, `Horror.Started` с `pulses` для шагов и бега, `Horror.Rejected reason=unsupported_asset` для визуала без mesh, `BodyCam.RecoveryExhausted` один раз на серию. Пока такого архива нет, runtime не закрывается.
