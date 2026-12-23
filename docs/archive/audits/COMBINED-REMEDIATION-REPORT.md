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

## Дополнение перед первой сессией

База аудита `5500a71`. Игра не запускалась. Релиз и deployment не выполнялись. Предыдущая матрица части E выше сохранена.

Локальные команды этого прохода, exit 0: `VoiceCodec.Tests.ps1` без Steam, `VoiceTransfer.Tests.ps1`, `VoicePolicy.Tests.ps1`, `Uncanny.Tests.ps1`, `BodyCam.Tests.ps1`, `Diagnostics.Tests.ps1`, `node --test test/remediation-roundtrip.test.js`, сборки Mimic, Uncanny, BodyCam, Diagnostics, Baboon. CI на новом дереве ещё не запускался, поэтому G0 не получает GO.

| ID | Implementation | Fixture | Telemetry | Runtime | Доказательство |
|---|---|---|---|---|---|
| PG-CI-01 | CODE_FIXED | PASS | — | WAITING_GAMEPLAY_LOGS | `VoiceCodec.Tests.ps1` компилирует только `CEGAVoiceWire.cs`. `Reject` на 32 байтах не `null`. |
| PG-DEPLOY-01 | CODE_FIXED | NOT_RUN в Actions | — | — | `publish` и `deploy` требуют `workflow_dispatch` и `inputs.deploy` на main. Прошлый автоматический deploy run `49714299195` был и этим коммитом не откатывается. |
| AUD113-01 | CODE_FIXED | PASS | PARTIAL | WAITING_GAMEPLAY_LOGS | `ReadFirst` и `Unpack` вызывают `VoiceWire.Reject` до чтения за концом. Odd PCM и legacy kind=3 отклоняются. |
| AUD113-02 | CODE_FIXED | PASS | PARTIAL | WAITING_GAMEPLAY_LOGS | Резерв считает весь буфер до terminal. Пакет на `MaxBytes` не пускает следующий. Четыре неудачных send из шести оставляют два в очереди. Deadline ставится и при `now=0`. |
| AUD113-03 | PARTIAL | PASS счётчиков terminal | PARTIAL | WAITING_GAMEPLAY_LOGS | `TakeTerminals` отдаёт sent/failed/expired/cancelled. `VoiceSync.Pump` пишет отдельное событие. Fanout expected/admitted фикстурой трёх peer не покрыт. |
| AUD113-04 | NOT_PROVEN | NOT_RUN replay | PARTIAL | WAITING_GAMEPLAY_LOGS | Повторная доставка и tombstone не добавлялись. |
| AUD113-05 | PARTIAL | NOT_RUN на `CreatureVoiceState` | PARTIAL | WAITING_GAMEPLAY_LOGS | `Take` больше не ставит бит для не-bool. Фикстура по-прежнему кормит маску в `VoicePolicy.Read`. |
| AUD113-06 | NOT_PROVEN | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | Окна exposure по молчащим видам не добавлены. |
| AUD113-07 | PARTIAL | PASS `FeedFacts` | PARTIAL | WAITING_GAMEPLAY_LOGS | `texture_mismatch` даёт TextureStatus ready и BindingResult failed. `Technical` при этом false. `Recover` вызывает те же методы. |
| AUD113-08 | NOT_PROVEN | прежний RecoverySeries PASS | PARTIAL | WAITING_GAMEPLAY_LOGS | `KeepFeedInFacility` по-прежнему вне серии. |
| AUD113-09 | PARTIAL | NOT_RUN счётчика импульсов | PARTIAL | WAITING_GAMEPLAY_LOGS | Выключение horror и `OnDestroy` вызывают `ReleasePulses`. Отдельного lease-объекта на двойное мяуканье нет. |
| AUD113-10 | PARTIAL | NOT_RUN учёта Destroy | PARTIAL | WAITING_GAMEPLAY_LOGS | Свои материалы пишутся в `ownedMaterials` и уничтожаются при замене, выключении и `OnDestroy`. Phantom уничтожается вместе с ними. |
| AUD113-11 | PARTIAL | PASS `PrivateLayer` | PARTIAL | WAITING_GAMEPLAY_LOGS | Без слоя, который есть у локальной камеры и отсутствует у другой, `ShowCopy` возвращает false и пишет `isolation_unverified`. |
| AUD113-12 | PARTIAL | PASS `ResourceReady` | PARTIAL | WAITING_GAMEPLAY_LOGS | Маска игрока требует mesh, renderer и materials. Поиск предметов раз в 5 с остаётся. |
| AUD113-13 | PARTIAL | PASS `MoodRead` | PARTIAL | WAITING_GAMEPLAY_LOGS | Правило instance/finite есть. `LookMood` по-прежнему не повторяет поиск instance, если поле уже найдено. |
| PG-OBS-01 | PARTIAL | PASS parser и один ZIP | PARTIAL | WAITING_GAMEPLAY_LOGS | Числа `attempts` и `pack` пишутся без кавычек. Повторный `op` отклоняется. Node-тест по-прежнему сам собирает один batch, это не вызов C# outbox. |
| PG-OBS-02 | PARTIAL | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | `Baboon.VoiceWindow` добавил `gate=voice`. Цепочка mood/path/movement не расширялась. |
| PG-OBS-03 | PARTIAL | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | Ранний `NetworkObjectId == 0` теперь вызывает `NoteVisual(..., network_unassigned)`. |
| PG-OBS-04 | NOT_PROVEN | прежний host0 PASS | PARTIAL | WAITING_GAMEPLAY_LOGS | Новой цепочки профиля нет. `action` по-прежнему проходит парсер. |
| PG-OBS-05 | NOT_PROVEN | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | Уникальный op приманки и сеть peer не переписывались. |
| PG-OBS-06 | NOT_PROVEN | NOT_RUN | PARTIAL | WAITING_GAMEPLAY_LOGS | Новых счётчиков кадра и навмеша нет. |

## GO / NO-GO

| Барьер | Итог | Почему |
|---|---|---|
| G0 | NO-GO | Локальный codec-тест и условие deploy исправлены. Три workflow на итоговом SHA ещё не зелёные: дерево не в CI. |
| G1 | NO-GO | Границы пакета, резерв буфера и лимит неудачных send проходят. Повторная доставка и смена объекта не доказаны. |
| G2 | NO-GO | Не-bool больше не выглядит известным состоянием. Планировщик двух мобов и exposure молчащих видов не собраны в ZIP. |
| G3 | NO-GO | Текстура и привязка разделяются. Обход recovery через watchdog и поздняя готовность приёмника не сведены в один dispatcher. |
| G4 | NO-GO | Импульсы и свои материалы снимаются, визуал без отдельного слоя не включается. Каталог 16 ресурсов и шкалы Fear/Insanity не подтверждены. |
| G5 | NO-GO | Парсер и один серверный ZIP проходят. По архиву ещё нельзя разложить отказ бабуина, лута, приманки и камеры по стадиям. |

Следующий шаг после коммита — дождаться verify без deploy. Игровой архив имеет смысл после GO по G0–G5, не вместо недостающих producer-цепочек.

## FINAL-01–11 после `6c16b85`

Игра не запускалась. Релиз и deployment не выполнялись. Предыдущие 53 ID, 21 ID PRE_GAME и матрица части E выше сохранены. Локально заново прошли codec, transfer, policy, uncanny, bodycam, diagnostics, baboon и сборки DLL. `node --test test/remediation-roundtrip.test.js` тоже прошёл; он по-прежнему сам собирает один JSON и не является выходом C# outbox.

| ID | Итог | Доказательство и граница |
|---|---|---|
| FINAL-01 | закрыт в приёме | `PlaybackLedger.Accept` вызывается до `Play`. Повтор той же операции — `duplicate`, другой `PlaybackOp` проходит, чужое поколение — `stale_generation`, 129-я свежая запись — `ledger_full`, недавний повтор не забывается. `object_not_ready` пишет `playingOp`. |
| FINAL-02 | закрыт для кодека и terminal | `PackPhrase` и `Unpack` идут через `VoiceWire.BuildChunk` и `VoiceWire.Join`. Фикстура без Steam восстановила PCM `0.5`. Усечённый v2-заголовок на 32 байтах и нечётный хвост отклоняются. Три получателя дают два `sent` и один `failed` с peer. Список terminal не длиннее 64. `CancelAll` и потеря `NetworkManager` вызывают `Drain`. |
| FINAL-03 | закрыт для правила цели | `FactsFrom` удалён из `Recover`. Готовность считает `ReadObserved`: фактический `currentPlayer`, текстура и слот материала отдельно. `TechnicalReason` при правильной текстуре и чужой цели — `target_mismatch`. Непрочитанная цель — `target_unverified`. |
| FINAL-04 | закрыт для бюджета | `KeepFeedInFacility` и переключатель экрана корабля идут через `RecoveryDispatch.Admit`. Шесть неудач и 1000 повторов `missing` не увеличивают тяжёлый счётчик. Ручной switch остаётся доступен. Новая readiness `present` открывает новую серию. |
| FINAL-05 | закрыт для источника | `AudioLeaseBook` не отдаёт занятый источник. Отмена локальной серии не снимает shared bait. `StopLocal(false)` отменяет только свои lease. `Lease` смотрит метку конкретного существа и повторяет поиск метода, если сборка приманки появилась позже. |
| FINAL-06 | частично | Если все слои 16–31 заняты чужими камерами, план не выбирает слой. Пересечение масок берёт слой только как временное изменение с восстановлением прежней маски. Шесть разных визуальных образов по-прежнему не собраны: четыре категории делят сетку игрока. |
| FINAL-07 | частично | Если поле страха найдено раньше `Instance`, `LookMood` спрашивает экземпляр снова. `MoodBind` не считает NaN нулём. Диапазоны Fear 0–1 и Insanity 0–100 по закреплённым DLL в этом проходе не проверялись. |
| FINAL-08 | частично | Окно речи копится и на отказах: cooldown, нет игрока, дистанция, неизвестное состояние, приманка. `chasingPlayer` принимается только как объект Unity. Конечный `angerMeter` обязателен. Отдельного прогона двух мобов нет. |
| FINAL-09 | частично | `BaboonFearMath.Movement` различает тишину, порог, off-mesh и принятый путь без сдвига. `SetDestination` пишет `Baboon.MovementResult` с этой причиной. Баланс формулы не менялся. Полного архива стаи нет. |
| FINAL-10 | частично | После `SetScrapValue` сравнивается фактический `scrapValue`. Несовпадение пишет `price_mismatch` и не считается успешной ценой. Late join и один drop на всю смерть фикстурой не закрыты. |
| FINAL-11 | частично | `attempts=001` остаётся строкой и не попадает в JSON как число. Событие без записанного `operationId` отклоняется. Повторный ключ по-прежнему отклоняется. Сквозной ZIP из реального outbox C# не собран. |

## GO / NO-GO после FINAL

| Барьер | Итог | Почему |
|---|---|---|
| G0 | NO-GO | Предыдущий SHA `6c16b85` имел зелёные Gameplay и Diagnostics verify, deploy был skipped. Этот diff ещё не в CI. |
| G1 | GO для кода | Кодек, дедупликация и terminal получателя проходят без игры. Слышимость по-прежнему не подтверждена. |
| G2 | NO-GO | Окно отказов есть. Два моба с разными интервалами и архив «кто молчал» целиком не собраны. |
| G3 | GO для кода | Цель, текстура и бюджет восстановления разделены и вызываются из production-путей. Картинка на мониторе не смотрелась. |
| G4 | NO-GO | Источник и чужие маски камер закрыты. Шкалы страха не подтверждены, визуальные категории не различимы. |
| G5 | NO-GO | Парсер и один ручной ZIP проходят. Архив ещё не собран из выхода C# outbox по бабуинам, приманке и цене. |

## REG-01–08 после `886ddc86`

Локальные фикстуры codec, transfer, policy, uncanny, bodycam, baboon и diagnostics прошли. Diagnostics.Tests.ps1 отправил JSON, который записал `DiagnosticsOutbox` из строк `DiagnosticsText.Outcome`, на локальный API. В SQLite и ZIP есть `baboon-route`, `bait-1` и `price_mismatch`. Игра не запускалась. Релиз и deployment не выполнялись.

| ID | Итог | Доказательство |
|---|---|---|
| REG-01 | закрыт | `NotePlay` считает каждый вызов и не освобождает источник, пока звук играет. 100 одиночных проходов возвращают пул из 4. Четыре импульса держат слот до `ReleaseIfDone`. Двойное мяуканье планирует 2. `Cancel` снимает удержание. |
| REG-02 | закрыт | `Join` суммирует сэмплы до выделения массива. `totalSamples=1` при двух сэмплах даёт `malformed_size` без исключения. Усечённый kind=2 отклоняется. Поколение читается из ключа пакета. |
| REG-03 | закрыт | Приём сравнивает `VoiceLibrary.LobbyGeneration` с поколением внутри пакета. Чужое поколение — `stale_generation`. Смена instance id при старом времени старта — `stale_actor`, новый старт того же object id проходит. |
| REG-04 | закрыт | Сброс бюджета смотрит fingerprint `feed`, а не имя callback. 1000 вызовов recover/watchdog/ship с тем же `feed` не увеличивают тяжёлый счётчик. `receiver-arrived` открывает новую серию. Watchdog и ship вызывают `Finish`. |
| REG-05 | закрыт для масок | Занятый чужой слой не выбирается. Свободный слой только добавляется локальной камере. `RestoreBit` снимает добавленный бит и оставляет чужой. `StopLocal` и исчезновение фантома вызывают восстановление. |
| REG-06 | закрыт для счётчика | `Select` пишется при выборе записи. `Start` пишется после `PlayOneShot`. Отдельного архива по каждому виду в ZIP нет. |
| REG-07 | закрыт для причины пути | `PathRead` различает pending, invalid, no_progress и moved. Журнал движения берёт голос, дистанцию, порог, владельца и NavMesh из состояния бабуина. |
| REG-08 | закрыт | `price_mismatch` ставит `PriceFailed`, не `Priced`. Повторный заход не вызывает `Spawn` снова. |

Шкалы Fear 0–1 и Insanity 0–100 по DLL модов в этом проходе не подтверждались. Шесть разных картинок галлюцинации по-прежнему не собраны.

| Барьер | Итог после REG |
|---|---|
| G0 | NO-GO до зелёного CI на этом коммите. Deploy по-прежнему только вручную. |
| G1 | GO для кода. Поколение пакета и граница PCM проверяются тем же кодеком. |
| G2 | NO-GO. Счётчик старта отделён от выбора, архива по видам в ZIP нет. |
| G3 | GO для кода. Имя callback больше не сбрасывает бюджет. |
| G4 | NO-GO. Маски камер больше не портятся, шкалы страха и разные визуалы не подтверждены. |
| G5 | GO для фикстуры outbox. Живой игровой архив ещё не смотрелся. |

## RELEASE-01–06 после `ed639dd`

`version.json` — 1.113. Верх `CHANGELOG.md` — `## [1.113] — 2026-12-16`. Релиз не публиковался. `diagnostics.yml` публикует и деплоит только при ручном `workflow_dispatch` с `deploy=true` на `main`. Игра не запускалась. Слышимость, картинка, баланс и поведение существ остаются в RV-реестре.

Локально прошли codec, transfer, policy, uncanny, bodycam, baboon и diagnostics, включая C# outbox → API → SQLite → ZIP. Gameplay CI ставит Node.js 22 и `npm ci` до этой фикстуры.

| ID | Итог | Доказательство |
|---|---|---|
| RELEASE-01 | в коде | Workflow вызывает `setup-node` 22 и `npm ci --ignore-scripts --no-audit --no-fund` в `diagnostics`. Тест C# → ZIP не удалён. Зелёный runner ещё не получен. |
| RELEASE-02 | закрыт локально | `Update` вызывает `AudioLeaseBook.Service`. 100 одиночных, 4 шага, 5 импульсов бега, двойное мяуканье, TTL, уничтожение источника и отмена проходят через `Service`. Второй импульс мяуканья идёт через `NotePlay` и поколение. Выключение, смерть, смена раунда и teardown отменяют свои lease. |
| RELEASE-03 | закрыт локально | Сервер ведёт `SharedEpoch` и рассылает kind=4. Клиент принимает объявленную эпоху, а не свой `LobbyGeneration`. Хост 3 и клиент 1 сходятся. Предыдущий раунд — `stale_epoch`. |
| RELEASE-04 | закрыт локально | Watchdog и ship вызывают `Finish` от `TechnicalHealthy` после `ReadObserved`. Успех обнуляет попытки. Шесть отказов и 1000 тех же callback не открывают новую тяжёлую серию. |
| RELEASE-05 | закрыт локально | `CarriedLoot.Advance` после успешного Spawn при `price_mismatch` роняет предмет, не создаёт второй и не синхронизирует ложную цену. Повторный шаг ничего не повторяет. |
| RELEASE-06 | ждёт CI | DLL пересобраны. Три workflow на этом SHA ещё не подтверждены. |

| Барьер | Итог |
|---|---|
| G0 | NO-GO, пока Gameplay, Diagnostics и Installer на этом SHA не зелёные. Push не деплоит. |
| G1 | GO для кода. Общая эпоха отделена от локального счётчика. |
| G2 | NO-GO. Архива речи по видам в ZIP нет. |
| G3 | GO для кода. Успешный readback не тратит серию отказов. |
| G4 | NO-GO. Пул звуков обслуживается, шкалы страха и разные визуалы не подтверждены игрой. |
| G5 | GO для фикстуры outbox. Живой архив не смотрелся. |

## CI `6aa80c7` и финальная проверка

На SHA `6aa80c784b124281299b34b797bfd3edddc4842a` прошли Gameplay `49722406127`, Diagnostics `49722417926` и Installer `49722421969`. Publish и deploy в Diagnostics были skipped. Игровые карточки RV не переведены в пройденные.

Следующий коммит добавляет в контракт `plannedPulses`, `actualPulses`, `completed`, `cancelled`, `expired`, `poolCapacity`, `held`, `free`, `packetEpoch` и `currentEpoch`, повторный запрос эпохи после поздней регистрации и reconnect, один fingerprint камеры для recover, watchdog и ship, и постоянные буферы lease. G0 этого коммита подтверждается только его собственными тремя workflow. Push не деплоит.

## 1.113 опубликована, 1.114 ещё не в игре

v1.113 собрана из `13a8782` и опубликована. Три workflow этого SHA были зелёные, deploy не выполнялся. Игровая сессия владельца 1.113 не приняла: нет картинки BodyCam, нет обычной речи существ, мимик тихий, нет мяуканья, страх и галлюцинации почти не ощущаются. Это `MANUAL_FAIL` истории 1.113. Зелёный CI его не отменяет.

В 1.114 по редакции rev.2 в коде: `MatchPlayer` без выравнивания RMS и без усиления ×8; мимик +1 дБ в диапазоне 0–2 с ограничением по пику; источник голоса на громкости 1 без шины `creatureVoice`; preset `CoreAudibleV2`; слизь `BlobAI` / `Hydrogere=true` / 20–45 с; отказ не ставит второй полный интервал; страх читается из `StartOfRound.fearLevel`, ноль и отсутствие шкалы разделены; перед culling уничтоженная цель не читает имя; молчащий слот пула освобождается, отсутствующий источник называется `pool_unavailable`. Событие `Voice.PlayResult` проходит outbox → API → SQLite → ZIP. Игра не запускалась. Релиз 1.114 не публиковался. Слышимость, картинка, шкалы и поведение остаются `WAITING_GAMEPLAY_LOGS`. Отдельные визуальные исполнители галлюцинаций и полный контроллер личностей мимика этим коммитом не закрыты.

## Аудит f3b5bd4

Следующий коммит закрывает расхождение `PlayCreatureSample` и `PlayShared`: оба вызывают `VoicePlayback.Prepare/FromMeasures`, громкость 1, pitch 1, без шины `creatureVoice`. `referenceVerified` остаётся false, потому что точка захвата — вход кодировщика, а не декодированный proximity playback. Общая пауза перенесена в `NoteSuccess` после `PlayOneShot`. Короткий retry пишется в native due через `TakeRearm` и `Earlier`. Выбор мимика: library, transient для своего или безымянного донора, отказ для чужого. Страх больше не ищет `fearLevel` у плагина FearOverhauled. Insanity читается сырым значением 0–100. `Fear.SourceStatus`, `Insanity.SourceStatus` и `Horror.IntensityWindow` пишутся из production-методов и из тех же форматтеров в фикстуре. Имя цели в `ApplyCullingOverrides` заменяется transpiler внутри существующего rollback. Пул не считает Held-слот свободным только потому, что `isPlaying` ещё false. Цель без движения даёт фазу Imitate; Aggressive при движении остаётся Attack. Формула 75/25 не менялась.

Не закрыто: живой маршрут Dissonance не сопоставлен, поэтому MatchPlayer не объявлен 1:1. Речь слизи не проверена созданием компонента Skinwalkers. Картинка BodyCam не подтверждена render callback. Каталоги десяти аудиоэффектов и шести визуалов, полный state machine пула, личности LethalIntelligence и S1 не завершены. Игра не запускалась. Релиз не публиковался.

## REV3, барьеры G0–G5

`CEGA_1.114_CORE_RECOVERY_FULL_REV3.md` — актуальный источник. Игра не запускалась. Релиз не публиковался. Локации не менялись.

| Барьер | Статус | Доказательство |
|---|---|---|
| G0 | NO-GO | Этот коммит ещё не имеет трёх зелёных workflow. Публикация не выполняется. |
| G1 | INCOMPLETE | `SchedulerIntensity` сохранён. FearOverhauled 1.1.3 не имеет своего `fearLevel`: metadata DLL показывает `PlayerControllerBPatch` и member ref `fearLevel`/`playersManager`, типы эффектов `StressedProperties`, `ScaredProperties`, `HorrifiedProperties`, `PanicAttackProperties`. Игровой расчёт читает `StartOfRound.fearLevel`. Разрыв 64/65/80/600 с и два раунда с орбитой проверены фикстурой `Service`. Личности, визуалы и S1 не закрыты. |
| G2 | INCOMPLETE | `FairTurn` не возвращён. Заявка хранит lobby generation и round epoch раздельно. Смена раунда отменяет только playback прошлого epoch. Счётчик слизи растёт без успешного старта. Живой маршрут Dissonance не сопоставлен. |
| G3 | NO-GO | Картинка BodyCam не подтверждена. `PlayingUnowned` больше не возвращается как Free; `PlayingOwned` отделён. Слышимость мяуканья не доказана. Отказ 1.113 сохранён. |
| G4 | NO-GO | Отдельные личности мимика и визуальные исполнители не завершены. Баланс 75/25 не менялся. |
| G5 | INCOMPLETE | Окно страха, вложенные `bundle`/`clock` и `Voice.PlayResult` доходят до распакованного ZIP. Не каждый пакет REV3 имеет свой producer. |

Игры требуют график страха, слышимость, картинка, мяуканье и поведение мимика. Decoded proximity route Dissonance не сопоставлен, поэтому MatchPlayer не объявлен 1:1.

## REMAIN-01–09 после `ff0dd661`

Три workflow `ff0dd661` завершились успешно: Gameplay `49755031447`, Diagnostics `49755031414`, Installer `49755030997` (verify, не deploy). Это не закрывает REV3. Игра не запускалась. Релиз не публиковался. Формула 75/25 не менялась.

| Группа | Пункты | Состояние |
|---|---|---|
| Закрыто фикстурой | REMAIN-01, REMAIN-02, REMAIN-03, REMAIN-05, REMAIN-06 | Длительность — дельта монотонных мс, хвост длиннее 2 с в `observedUnknownMs`, `no_candidate` не попадает в `allowedMs`. Смерть закрывает player segment и не пишет `RoundSummary`; тот же секундный слот не измеряется повторно, `HasLatest` сбрасывается. Граница окна не рвёт round rise: t=14→15 даёт +0.6 для fear, insanity и intensity; пропуск слота даёт rise 0. `SetConsent(false)` выбрасывает агрегаты и счётчики ворот; повторное включение их не публикует. `ReportsMood` гасится в `OnDestroy`. `Touch("Slime")` не увеличивает present и не доказывает компонент. |
| Частично | REMAIN-04, REMAIN-07, REMAIN-08 | `patchInstalled` проверяется через `Harmony.GetPatchInfo`, а не по наличию `MethodInfo`. Классы `StressedProperties` и соседние не дают `effects=active`. DLL Insanity 1.113 содержит `Insanity`, `AddInsanity`, `InsanityDecayOutdoor`, `InsanityRateInFacility`; `scaleVerified=false`. Контекст Nearby/Alone/Threat/Chased/Damage — `observed_context`, не доказанная причина шкалы. Отказ fairness больше не удаляет живого ожидающего. Кеш PCM ограничен 32 записями и не привязан к уничтожению клипа. Dissonance, тихая речь по VAD, donor fallback и совпадение хоста с клиентом не закрыты. Мяуканье читается только из `noiseSFX` и `fleeSFX`. Пул пишет `physicalPresent`, `physicalReady`, `physicalAvailable`. Замена rig отменяет старые lease. Слышимость не доказана. |
| Не начато | REMAIN-09 | Render observation BodyCam, личности мимиков, native decision adapter и обман, исполнители приседания и взгляда, полная имитация привычек, десять аудиокатегорий как исполнители, шесть визуальных категорий, S1 NavMesh/Dusk/prefab/TMP, D2. `PersonalityAssigned personality=unverified reason=adapter_missing` остаётся диагностикой отсутствующего адаптера. |

| Барьер | Статус | Доказательство |
|---|---|---|
| G0 | NO-GO | Зелёные workflow относятся к `ff0dd661`. У этого коммита своих трёх workflow ещё нет. Публикация не выполняется. |
| G1 | INCOMPLETE | Длительности, сегмент игрока и round chain закрыты фикстурой. Эффекты страха и шкала безумия не наблюдались. Личности и S1 не начаты. |
| G2 | INCOMPLETE | Ожидание fairness сохраняется. Маршрут Dissonance не сопоставлен. |
| G3 | NO-GO | Картинка и слышимость мяуканья не подтверждены. Отказ 1.113 сохранён. |
| G4 | NO-GO | Личности и обман не реализованы. |
| G5 | INCOMPLETE | Новые поля длительности входят в `clock` и проходят разбор ZIP для прежнего окна. Не каждый пакет REV3 имеет producer. |

## CAM-01-A–H по журналу 1.114

Отказ сессии 04 (`texture_mismatch` после `target=dead`) сохранён. HEAD на начало работы: `4190424`. Освещение 1.115 не откатывалось. Игра не запускалась, релиз не публиковался.

| ID | Production | Доказательство |
|---|---|---|
| CAM-01-A/B | `NextRevision`, `SelectedIndex`, `Transition`, `Recover` | Смена actual/режима увеличивает ревизию при том же игроке. Мёртвая цель радара не заменяется живым запасным. Ожидание с другой ревизией отменяется, попытка не тратится. |
| CAM-01-C | `TechnicalReason`, `ReadObserved` | `material_mismatch` и `texture_mismatch` разделены. BetterMonitors по-прежнему не переписывает слот CEGA. |
| CAM-01-D | `HasRecentValidPass`, `HasFreshPass`, кадр ±1 | Новый незавершённый проход не стирает последний годный для здоровья. Recovery по-прежнему требует проход после Apply. Скачок кадра больше 1 отвергается. |
| CAM-01-E/F | `RecoveryDispatch` | Шесть отказов, затем один отказ серии. Новая ревизия в отпечатке открывает новую серию. Ручной switch по-прежнему доступен. |
| CAM-01-G | те же хуки OpenBodyCams 3.0.13 | `ManualCameraRenderer.LateUpdate` не патчится. Снимок света сохранён. |
| CAM-01-H | `BodyCam.RecoverResult` | `trigger`, `revision`, `terminal` проходят в detail и в локальный ZIP как `cam-42`. Пиксели не доказаны. |
