# Реестр игровых проверок

### RV-SOLO-ADMIN — Админка одиночного хоста

Implementation: CODE_FIXED. Fixture: проверка политики доступа без игры. Telemetry: события `SoloAdmin.ModeResult` и `SoloAdmin.SpawnResult` в LogOutput.log, передача зависит от согласия на диагностику. Runtime: WAITING_GAMEPLAY_LOGS.

В одиночной игре открыть F8, проверить урон, полёт через стены, выключение внутри стены, создание и подбор лута, появление моба на NavMesh, поиск и метку. Проверить размеры комплекса. Затем подключить второго игрока и убедиться, что панель закрылась, бессмертие и ноклип отключились, создание недоступно. PASS — обычное управление восстановлено, объекты работают и ошибок нет. FAIL — режим остаётся активным в сети, игрок застревает или создание вызывает исключения. Сохранить LogOutput.log.

Единственный реестр ожидающих журналов. Краткий симптом — в [KNOWN-ISSUES.md](KNOWN-ISSUES.md). Как снять архив — в [TESTING.md](TESTING.md).

Оси одной карточки: implementation, fixture, telemetry, runtime. Кодовый этап может быть `CODE_FIXED + PASS + PARTIAL + WAITING_GAMEPLAY_LOGS`. Это не приёмка в игре. REV-04 (миграция старых персональных отчётов) — `WAIVED_BY_OWNER`.

Строка `CEGA outcome: Event.Name op=... key=value` проходит фильтр ErrorsOnly и становится `eventType` и `detail`. Общий ключ — `op`. Имен, Steam ID, голоса и маршрутов в ней нет.

Опубликована v1.113, SHA `13a8782`. Игровая сессия владельца её не приняла: BodyCam без картинки, речь существ не слышна, мимик слишком тихий, мяуканья нет, страх и галлюцинации почти не ощущаются. Это `MANUAL_FAIL` для 1.113. Игровая приёмка v1.114 (`5be03ab`) провалена: внутри комплекса почти нет изображения мира, HUD жив, BodyCam ломается после смерти и restart. Карточки REV3 остаются `WAITING_GAMEPLAY_LOGS`. BodyCam, MatchPlayer, мяуканье, хоррор и AI мимиков не закрыты.

### RV-LAYOUT-01 — Ветвления и первая волна
Приоритет P1. Связано с RV-MOOD-01 и RV-HORROR-01. Runtime: WAITING_GAMEPLAY_LOGS.

В старых локальных отчётах на Experimentation было 19 SHFlow из 29, включая короткие тесты. Это ориентир для проверки разнообразия. В 1.152 вес Storehouse снижен только для исходного веса 1200 на Experimentation с альтернативами. Сравнить разные сиды, а на каждом сиде сверить граф хоста и клиента. В `Facility.Branches` сравнить число запланированных веток. В `Facility.Layout` записаны тупики и независимые кольца до и после соединения дверей в уже изменённом графе. В 1.153 генератор предпочитает совместимые боковые коридоры, замыкающие кольцо. Проверьте доступность входа по альтернативному пути на одинаковых сидах у хоста и клиента. Они включают вход и намеренные конечные комнаты. Для оценки сокращения веток нужны парные прогоны на одном сиде и интерьере с прежней и новой версиями в отдельных лобби.

PASS — у хоста и клиента совпадают граф и проходы, на месте выходы и комнаты заданий. На обычной высадке `Enemy.OpeningWave` фиксирует план и время выхода до отправки в вентиляцию. При стандартном интервале от 120 секунд нет запланированного выхода до 45-й секунды по часам уровня. Проверить на D и S реальный момент встречи и причину первой смерти. FAIL — расхождение карты, потерянный выход, зависшая вентиляция или ранняя обычная волна с нарушением лимита. Уличный враг и спавн стороннего мода требуют отдельной атрибуции.

### RV-MOOD-01 — Раздельные страх и безумие

В 1.152 изменены три параметра InsanityModV81. На обычной луне в спокойном комплексе без иных модификаторов ожидается +0,20 в секунду либо +0,12 со светом и напарником. Проверить в паре на D и S по `Horror.IntensityWindow`, `Stress.Window`, `Horror.GateWindow` и `Horror.Started`. PASS — виден рост в обоих сценариях, игрок замечает тихие эффекты после 20 и иногда визуальные после 40. FAIL — длительный ноль внутри, отклонение всех доступных эффектов или эффект во время ближней атаки. Слышимость и напряжение подтверждает игрок.
Связанные ID: MOOD-ARCH, FEAR-02, INSANITY-03, SCHED-01, SCHED-02
Приоритет: P1
Происхождение: CEGA-MOOD-OVERHAUL-01, этап 2. Этапы 1, 3–6 не закрыты.
Implementation: PARTIAL. Формула Intensity 0.75/0.25 остаётся диагностикой. Доступ к галлюцинациям идёт от Insanity, накопленный стресс укорачивает уже выбранный интервал, а при отключении стресса это делает Fear (`mood-overhaul-v1`). Пороги FearOverhauledFORK сверены по DLL: fearNeeded 0.01 / 0.25 / 0.50 / 0.85. Скорость, выносливость, подъём и прыжок без потери выносливости в конфиге форка включены, Adrenaline включён. CEGA своих множителей не добавляет: значения пишет FearOverhauled. В InsanityModV81 есть VoiceHaunt, CameraShakeManager с порогом около 90 и VFXManager.SetBlackout / UpdateTunnelVision / ClearEffect. Дополнительные heartbeat, shake и blackout в CEGA не включены. Смех девочки не подключён: у DressGirlAI нет клипа смеха. Снимок освещения 1.115 не менялся.
fixture: PASS для порогов, hysteresis, AdjustedGap(30, fear=1)=24 и весов (`Uncanny.Tests.ps1`); telemetry: PARTIAL, отдельные Fear.StateChanged / Horror.EffectResult в outbox не добавлялись; runtime: WAITING_GAMEPLAY_LOGS. Слышимость и видимость эффектов не подтверждены. Бюджет 0.2 мс не измерялся.

### RV-VOICE-01 — Мимик выбирает и запускает общую фразу
В журнале 1.126 клиента были отказы передачи полки и только локальное воспроизведение у обычных мобов. Голосовые блоки примерно по 3 КБ превышали стандартный нефрагментированный лимит NGO 1296 байт. В 1.127 используется ReliableFragmentedSequenced. Общая реплика обычных мобов привязана к сетевому объекту, как и у мимиков. Проверить хоста и клиента в одном лобби, включая `Voice.ShelfAccepted`, общий `op` и слышимость записи другого игрока. Runtime: WAITING_GAMEPLAY_LOGS.
Связанные ID: STAB-09, RT-12, GAME-11
Приоритет: P1
Происхождение: RUNTIME_PENDING
Implementation: CODE_FIXED (локальный образец без библиотеки не стартует; `Mimic.VoiceSent` после доставки всех фрагментов); fixture: PASS (разбор строки outcome); telemetry: PARTIAL; runtime: WAITING_GAMEPLAY_LOGS
Симптом: выбор записи логировался текстом BepInEx и не доказывал цепочку хост → клиент → Play.
Ожидание: playback kind=3 идёт пакетом версии 2, и каждый фрагмент несёт тот же `PlaybackOp`. Версия 1 kind=3 отклоняется. Хост пишет `Mimic.VoiceQueued` только для допущенных peer, а `Mimic.VoiceSent` — когда насос подал все фрагменты этой передачи. Клиент пишет `Mimic.VoiceReceived` и `Mimic.VoicePlayStarted` с тем же `op=voice-N`. Общей паузы между существами нет: каждое ждёт свой интервал. Если в пределах 30 м никого нет, фраза не начинается и запись библиотеки не тратится.
Условие: живой мимик, общая фраза, отправка логов включена.
PASS: цепочка selected → sent → started на участниках одного `op`.
FAIL: selected или sent есть, терминальный исход rejected без последующего started.
INSUFFICIENT_EVIDENCE: мимик молчал или архив без `CEGA outcome`.
Ручное: слышали ли одну и ту же фразу. Лог слышимость не доказывает.
Следующее действие: ждать архив, где мимик говорил.

### RV-VOICE-02 — Полка голоса и обрыв клиента
Связанные ID: GAME-11, RT-12
Implementation: CODE_FIXED (одна очередь, CancelPeer/CancelAll, не больше 4 пакетов за проход, 256 фрагментов, полка сдаётся после 4 отказов); fixture: PASS (`VoiceTransfer.Tests.ps1`); telemetry: PARTIAL; runtime: WAITING_GAMEPLAY_LOGS
Условие: несколько игроков, затем выход одного во время передачи.
PASS: sent завершается или обрыв не копит очередь без предела.
FAIL: очередь растёт после отключения.
INSUFFICIENT_EVIDENCE: соло-хост.
Ручное: не требуется, если в архиве есть peers и нет роста очереди.

### RV-MEM-01 — Память погибшего донора
Связанные ID: LOGRUN-03, REV-01, RT-01
Implementation: CODE_FIXED; fixture: PASS (NM-T1, T11); telemetry: READY_FIXTURE; runtime: WAITING_GAMEPLAY_LOGS.
Доказательства: MemoryRoster.Observe/BindActor, MimicMemory.NoteMotion/Choose, Uncanny.Harness.cs. Смерть замораживает профиль. Проверить в лобби readback действий и отсутствие новых наблюдений.

### RV-MEM-02 — Освобождение слота
Связанные ID: REV-02, RT-03
Implementation: CODE_FIXED; fixture: PASS (NM-T2, T5); telemetry: READY_FIXTURE; runtime: WAITING_GAMEPLAY_LOGS.
MemoryRoster.End освобождает профиль после последней ссылки. Повторное подключение получает новое поколение. Проверить переподключение в лобби.
Журнал хоста за 25.12.2026 содержит 16 493 создания и 16 492 освобождения профиля. Пустые слоты с ID 0 теперь отсекаются по привязке игрока к слоту. Проверить сохранение профиля хоста при пустых слотах и рост счётчиков при движении.

### RV-AI-01 — Пауза и смена владельца
Связанные ID: GAME-07, STAB-05
Implementation: PARTIAL; fixture: PASS для выбора по профилю (NM-T6); telemetry: READY_FIXTURE; runtime: WAITING_GAMEPLAY_LOGS.
UncannyPlugin.StartMemory/ServiceMemory/CancelMemory проверяют владельца и локальное состояние. Передача владения и отмена при атаке требуют проверки в игре. Подробности в docs/design/MIMIC_MEMORY_IMPLEMENTATION.md.

### RV-CARRY-01 — Модель в руках
Связанные ID: GAME-03, GAME-04, REV-05
Implementation: PARTIAL (повтор не чаще 0,5 с, после 8 неудач предмет пропускается); fixture: PASS на правилах лута; telemetry: MISSING для визуала; runtime: WAITING_GAMEPLAY_LOGS
Ручное: виден ли предмет в руке у клиента.

### RV-CARRY-02 — Падение после смерти
Связанные ID: GAME-05, RT-05
Implementation: CODE_FIXED; fixture: PASS; telemetry: PARTIAL (`Carry.DropResult stage=spawned`); runtime: WAITING_GAMEPLAY_LOGS
PASS: один `op=carry-<id>` и одна цена не выше 12.
FAIL: второй spawned на тот же id.
Ручное: подобрали ли предмет. Лог подбор не доказывает, если никто не поднимал.

### RV-VOICE-03 — Профили речи
Implementation: CODE_FIXED для таблицы профилей, запрета Silent/неподтверждённого Stealth и раздельных интервалов; fixture: PASS (`VoicePolicy.Tests.ps1`, `VoiceCodec.Tests.ps1` для версии протокола и повторного подключения); telemetry: PARTIAL; runtime: WAITING_GAMEPLAY_LOGS
Known ставится только если обязательные поля типа прочитаны. Отсутствующее поле не превращается в false или 0. Stealth молчит, если аренда приманки неизвестна. Индивидуальный интервал берётся из профиля, общая пауза остаётся отдельной. HORROR-08 не менялся.

### RV-HORROR-01 — Галлюцинация

В 1.122 шесть визуальных категорий используют статические меши и снимки скелетных мешей. Выбор точки проверяет границы кадра и линию видимости. Проверить каждую категорию глазами игрока и на камерах наблюдения, отсутствие коллизии и взаимодействия, исчезновение под взглядом, очистку после смерти и возврата на орбиту. В журнале ожидается Horror.Started с типом эффекта либо причина отказа. Видимость в игре ещё требует проверки.
Связанные ID: STAB-01, LOGRUN-04, RT-06
Implementation: PARTIAL (шаги берутся из `StartOfRound.footstepSurfaces[].clips`, поля `PlayerControllerB.footstepSFX` в v81 нет; бег использует тот же каталог и отдельный интервал; серия считает импульс только после Play; визуал копирует mesh без сети и физики; категория без mesh не стартует; `MoodSampler.Service` один раз читает страх и безумие и тем же снимком кормит планировщик; default-структура не считается Ready; разрыв длиннее 64 слотов сначала закрывает открытое окно; длительность уровня — монотонная дельта, не +1000 мс, хвост длиннее 2 с уходит в `observedUnknownMs`; смерть не ставит `RoundLanded=false`); fixture: PASS (`Uncanny.Tests.ps1`: 0.9 и 80 → intensity 0.825, уровень 4; окно с пропусками не склеивает rise; t=0/1/80 даёт 3 captured и 78 missed; раунд A max 0.8, орбита 0.95 ни в один итог, раунд B max 0.4; t=14→15 даёт round rise 0.6; пропущенный слот rise 0; смерть в том же секундном слоте не измеряет его повторно и не пишет итог раунда); telemetry: PARTIAL (`Horror.IntensityWindow` с рядом, `bundle` и `clock`, `Fear.SourceStatus`, `Horror.GateWindow`, `Horror.RoundSummary` через outbox → API → SQLite → распакованный ZIP); runtime: WAITING_GAMEPLAY_LOGS
В 1.153 проверить последовательность шагов, записи голоса и силуэта того же напарника. В `Horror.Started` и `Horror.Ended` с `op=crew-sequence` видны этапы, в `Horror.Rejected` причины отмены. Проверить отмену при нападении, смерти и возвращении на корабль. На клиенте нужна ранее воспроизведённая запись.

Ожидание: эффект только из готового кандидата. Отказ ждёт 2/5/15 с и не тратит успешный интервал 45/25/15/8. На корабле галлюцинации не включались специально.
Ручное: увидел ли игрок фантом.

### RV-BAIT-01 — Мяуканье
Связанные ID: GAME-08, STAB-03, RT-07
Implementation: PARTIAL (обычное мяуканье только из `noiseSFX`, тревожное из `fleeSFX`; произвольный `AudioClip` по типу больше не выбирается; слышимость не доказана); fixture: PASS; telemetry: MISSING для PlayStarted приманки; runtime: WAITING_GAMEPLAY_LOGS
Ожидание: звук от живого врага, в том числе без котов на луне, с паузой между фразами.
Ручное: слышал ли клиент.

### RV-BABOON-01 — Страх от крика
Связанные ID: GAME-09, RT-08
Implementation: CODE_FIXED; fixture: PASS (`Baboon.Tests.ps1`); telemetry: PARTIAL (переходы есть, допуск голоса и фактический отход не подтверждаются); runtime: WAITING_GAMEPLAY_LOGS
Повторная атака одиночного моба: INSUFFICIENT_EVIDENCE. [Матрица и требования к диагностике](specs/BABOON_VOICE_RUNTIME_VERIFICATION.md).
PASS: коррелированный сигнал, ожидаемый переход и наблюдаемый отход при достижении порога. После тишины страх спадает, а рация не меняет stage.
Ручное: выглядит ли отход правдоподобно. Координаты в лог не пишутся.

### RV-NAV-01 — Нечитаемая сетка
Связанные ID: CEGA-15, LOG-04, RT-09
Implementation: INVESTIGATING; fixture: PASS для разбора имени меша; telemetry: PARTIAL (существующий `NavMesh.UnreadableMesh`); runtime: WAITING_GAMEPLAY_LOGS
Доказательство: 21 сообщение в сессиях 1.92 и 1.86, владелец сборки неизвестен. Виновник не назначается по имени меша.
Следующее действие: в новом архиве смотреть сцену и stack. Патч навмеша без атрибуции не ставить.

### RV-NET-01 — Хеши префабов
Диагностика спавна в 1.142: Enemy.SpawnRejected содержит индекс, размер таблицы и причину отказа при приёме сообщения вентиляции. Исключения SpawnEnemyGameObject сохраняются с типом исключения и индексом. Повторы ограничены, исходные исключения передаются дальше. События доступны в ErrorsOnly при включённой отправке. Для проверки сопоставить журналы хоста и клиента одной высадки. Отсутствие событий не подтверждает успешный спавн.

Связанные ID: LOGRUN-05, RT-10
Implementation: CODE_FIXED (запись только после readback); fixture: PASS; telemetry: PARTIAL (снимок mapHash/canonicalHash); runtime: WAITING_GAMEPLAY_LOGS
В журнале 25.12.2026 зафиксированы `zerosFailed=4`, `pairsFailed=4`, `activeZeros=1`. На v81 значение читается из корневого NetworkObject. До начала сетевой игры проверяем запись, при неудаче возвращаем прежние значения. Входящую запись добавляет сама игра. Проверить счётчики и двери при подключении и после высадки.
PASS: хост и клиент одного лобби сходятся по обоим хешам.
FAIL: расхождение в одном раунде. Разные этапы реестра не сравнивать.

### RV-CAM-01 — Правый монитор
Симптом 1.123: лицо игрока или передняя часть маски закрывают обзор на мониторе. В 1.124 CEGA BodyCam скрывает внешнюю модель и детали головы цели только внутри HDRP TryCull для камеры монитора и восстанавливает свойства рендереров при выходе из метода. PASS: на мониторе виден мир глазами выбранного игрока или мимика, при переключении цели изображение обновляется, голова и экипировка обеих целей видны другим игрокам. Картинка в лобби ещё не проверена.
Связанные ID: LOGRUN-08, RT-11
Implementation: PARTIAL (ревизия цели меняется при смене игрока, actual target, attachment или режима, а не только instance id; выбранный радаром игрок сохраняется и после смерти; ожидание кадра отменяется как `superseded`, если ревизия сменилась; здоровье кадра и подтверждение recovery разделены; материал и текстура дают разные причины; `trigger`, `revision` и `terminal` остаются в detail). Отказ 1.114 `texture_mismatch` после смерти не стирается. fixture: PASS для ревизии, отмены, бюджета и раздельного pass (`BodyCam.Tests.ps1`); сквозной `cam-42` с trigger доходит до локального ZIP. telemetry: PARTIAL; runtime: WAITING_GAMEPLAY_LOGS
`hdrp_callback` не доказывает ненулевые пиксели. Сборка 1.115 по-прежнему откатывает освещение по первому снимку. Соседний кадр Cull/Begin допустим, скачок больше одного кадра отвергается. `ManualCameraRenderer.LateUpdate` не патчится. BetterMonitors по-прежнему не перепривязывает монитор CEGA. Игровая картинка после смерти не принята.

### RV-LIGHT-01 — Полностью чёрный комплекс

Status: CLOSED_USER_CONFIRMED. Пользователь подтвердил, что причиной было задание Contracted «Проверка отключения». Blackout Audit уже отключён в профиле.

Историческое подтверждение: в журнале Experimentation, Level1Flow, Contracted отключил 59 светильников и NightVision игроков. Короткие включения совпадали с событиями `Blackout ambient surge pulsed`. Активное задание на скриншоте — «Проверка отключения».

Если чёрное помещение повторится без Blackout Audit, собрать журналы хоста и клиента для отдельной диагностики.

### RV-API-01 — Живой архив
Связанные ID: GAME-10, LOGRUN-07
Implementation: CODE_FIXED для снимка сцены и фильтра; fixture: PASS санитайзера; telemetry: PARTIAL; runtime: WAITING_GAMEPLAY_LOGS
PASS: ZIP новой сборки содержит eventType outcome и не содержит имён.
`manifest.complete` само по себе не PASS.

### RV-PERF-01 — Кадры и память
Связанные ID: GAME-11, LOGRUN-06, RT-13
Implementation: CODE_FIXED (окно пишет samples, seconds, filtered, overflow, ram или unavailable); fixture: PASS; telemetry: PARTIAL; runtime: WAITING_GAMEPLAY_LOGS
Старый `ram=0` не считается нулевой памятью. Сравнивать FPS только на одной луне и погоде.

### RV-SAVE-01 — Scrap Keeper
Связанные ID: GAME-12, RT-14
Implementation: NOT_APPLICABLE для патча без нового лога; fixture: NOT_RUN; telemetry: MISSING; runtime: NEEDS_MANUAL_OBSERVATION
Условие: отдельный слот, гибель команды с купленным складом и без него.

### RV-COMPAT-JUNK — Junk Radar
Implementation: CODE_FIXED (ветка Matty отключена); runtime: WAITING_GAMEPLAY_LOGS
Нужен журнал появления лута, не повторный патч.

### RV-COMPAT-SHIPLOOT — Стоимость лута на корабле
runtime: WAITING_GAMEPLAY_LOGS
Разложить лут на обоих этажах, сравнить сумму при сканировании у хоста и клиента. Проверить предмет за пределами корабля и выгруженный из виртуального склада.

### RV-COMPAT-SCAN — Метки сканера
runtime: WAITING_GAMEPLAY_LOGS
Пиво, лопата, тележка, мусоросжигатель у хоста и клиента.

### RV-COMPAT-TERMINAL — Маршруты лун
runtime: WAITING_GAMEPLAY_LOGS
`constellations` и цена после квоты.

### RV-COMPAT-TMP — Атлас шрифта
runtime: WAITING_GAMEPLAY_LOGS
В журнале 25.12.2026 из 48 записей `font atlas unreadable` 12 относятся к LoadingText/LoadText и 36 к EndgameStats. При повторном запросе той же буквы для нечитаемого атласа TextMeshPro переходит к резервным шрифтам. Проверить загрузку, заметки и штрафы на двух последовательных высадках. Первая диагностическая запись допустима.

### RV-COMPAT-BUNDLE — Ускоритель AssetBundle
runtime: INSUFFICIENT_EVIDENCE
Совпадающий симптом в журналах CEGA не подтверждён.

### RV-COMPAT-MIC — Микрофон и ловушки
runtime: INSUFFICIENT_EVIDENCE
Причина по старым логам не установлена. Новый патч не ставился.

### RV-COMPAT-TEXT — Русский текст
runtime: NEEDS_MANUAL_OBSERVATION
Динамические фразы и текстуры. Experimentation: проверить строку CONDITIONS при посадке с погодой Gusty и Clear; остальные описания лун проверять отдельно. Open и Close: проверить открытие и закрытие шкафа с обычной и переназначенной клавишей; английский остаток или потеря клавиши — fail. Change: проверить подсказки стойки костюмов; действие переводится, название костюма сохраняется без изменений. Use lever: проверить подсказку рычага с обычной и переназначенной клавишей; английский остаток или потеря клавиши — fail. Start ship и Land ship: проверить подсказки рычага при взлёте и посадке, включая переназначенную клавишу; английский остаток или потеря клавиши — fail. Power button и Send voice: проверить подсказки рации при включении, выключении и передаче голоса, включая переназначенные клавиши. Use horn: проверить подсказки гудков в HUD и сохранение назначенной клавиши; варианты airhorn, clown horn и loud horn дополнительно покрыты fixture. Use key: проверить подсказку на двери и в HUD с ключом, включая пробелы в скобках и сохранение назначенной клавиши. Switch lights: проверить русскую подсказку выключателя корабля до и после переключения, включая назначенную клавишу; английская подсказка или потеря клавиши — fail. Pet cat и was left behind: проверить подсказку с назначенной клавишей и системное сообщение с именем игрока; английский остаток или потеря имени/клавиши — fail. Нужен скриншот владельца после обновления словаря. NO SURVIVORS: исходный спрайт должен остаться без CegaStamp; при гибели всей команды и повторном отчёте не должно быть русской дублирующей надписи. Остальные подписи отчёта сохраняются. Требуется сборка CEGARussianFont и визуальная проверка владельцем; скриншот до исправления показывает наложение, после исправления данных нет.

### RV-COMPAT-SLENDER — Слендермен
runtime: DISABLED_BY_DESIGN для естественного спавна; WAITING_GAMEPLAY_LOGS для листков.

### RV-COMPAT-SEASON — Новый год
runtime: WAITING_GAMEPLAY_LOGS
Гирлянды, снег, дропшип, ёлка.

### RV-COMPAT-INSTALL — Установщик
runtime: WAITING_GAMEPLAY_LOGS
Матрица обновлений 1.30–1.62 не пройдена. Агент игру и установленные файлы не меняет.
При распаковке установщик восстанавливает имена Equinoxe.mp3 и Oxygene.mp3. Проверить, что фон переключается на оба трека без ошибки 404, а плейлист бумбокса остаётся отдельным.

### RV-COMPAT-PARENT — PlayDropSFX, InvalidParent, RollingGiant
В журнале 25.12.2026 при выходе сетевой менеджер уже отсутствовал в обработчиках NeedyCats, CruiserImproved и LethalMoonUnlocks. Проверить, что выход проходит без исключений, прогресс лун сохраняется и повторное подключение работает.
Implementation: PARTIAL; fixture: проверка сетевых обращений; runtime: WAITING_GAMEPLAY_LOGS.
В архиве 2026-12-15 при выходе стек указывает RollingGiant.CustomConfig.SetCurrentAi, IL_0152. В DLL 2.6.3 перед чтением IsHost и IsServer отсутствует проверка NetworkManager.Singleton на null. CEGA проверяет полученный менеджер перед каждым чтением; при отсутствии менеджера сохраняется обновление настроек без сброса сетевых существ. PASS: выход без этого исключения, смена режима в лобби работает. FAIL: исключение или пропавшая смена режима. Нужен новый журнал выхода.

История: карточки открыты 15.12.2026 по коду после v1.112 и по старым журналам 1.86–1.105. Игровой прогон 1.112 не выполнялся.

### RV-STARTUP-01 — Автоматический выбор Online
Implementation: PARTIAL; fixture: NOT_RUN; telemetry: local BepInEx; runtime: WAITING_GAMEPLAY_LOGS.
Симптом: экран выбора остаётся после PR #88. Точная причина не подтверждена. Эксперимент 1.3.15: после стабильности активной кнопки вызывается ChooseLaunchOption(true) напрямую, без UnityEvent; ожидание 120 секунд, наблюдение исчезновения кнопки 20 секунд. Готовность LethalLevelLoader и фактическое главное меню не подтверждены. Компиляция и fixture не выполнены. Тестовая копия игры готовится отдельно от Steam; запуск копии и общие сохранения не проверены. При неоднозначности сохраняет ручной выбор.
PASS: холодный запуск с AutoSelectOnline=true переходит в главное меню без ввода; Steam-лобби работает. При false ручное меню сохраняется.
Наблюдение игрока 1.3.15: экран исчезает самостоятельно спустя несколько секунд, слышен щелчок. Режим и источник звука не подтверждены. Эксперимент 1.3.16: CanvasGroup.alpha=0 на ограниченном общем контейнере двух кнопок, восстановление при завершении/ошибке/ручном выборе. Лог фиксирует кадры применения и восстановления, но не число фактически отрисованных кадров. Игрок подтвердил для 1.3.16 отсутствие кнопок Online/LAN, но видимость заголовка «Режим запуска». 1.3.17 дополнительно подавляет отрисовку точного текста заголовка в pre-init сцене, восстанавливая исходный cull при выходе из автоматического выбора. Игрок подтвердил исправление стартового экрана в 1.3.17 и сообщил о длительной загрузке. Отдельная проверка Steam-лобби, ручного fallback и свежий журнал отсутствуют. Звук не изменён. Сборка и fixture не выполнены.
FAIL: экран виден хотя бы один кадр, выбран LAN, повторная инициализация или ошибка. Нужен LogOutput.log с Startup.AutoSelectOnline и версия DLL. Ручное: проверить отсутствие видимого промежуточного экрана.

1.3.18: экспериментальный CEGA overlay с текстовым логотипом и неопределённым индикатором, стартует из lifecycle PreInitSceneScript, закрывается при ручном выборе, ошибке, shutdown, таймауте 145 с или обнаружении интерактивной кнопки в MainMenu после выбора Online. Это эвристика, не доказательство полной готовности. Ранний Unity splash не заменён. PASS: игрок видит CEGA вместо чёрного экрана, затем доступное меню без дополнительного ожидания; FAIL: перекрытие меню, зависание, недоступный fallback. Локальный лог Startup.Splash shown/closed с причиной. Компиляция, fixture и игровая проверка не выполнены.

1.3.19: игрок подтвердил работу загрузочной заставки 1.3.18, но видел Unity, Zeekerss и Warning. Overlay теперь создаётся при установке AutoSelectOnline, использует оригинальную текстуру Branding.logo при её доступности, иначе сохраняет текстовый fallback. Вступительные экраны визуально перекрываются, их таймеры и логика не изменены. Unity splash до BepInEx не изменён. PASS: оригинальный баннер виден, Zeekerss/Warning не видны, меню доступно; FAIL: лишние экраны, текстовый fallback при доступном ресурсе или зависание. Компиляция и fixture не выполнены.

1.3.20: игрок подтвердил работу 1.3.19, замечание — слишком крупный логотип. Исправление: отдельный верхний контейнер шириной 68% экрана, высотой 24% и верхним отступом 12 единиц Canvas; AspectRatioFitter ограничен этим контейнером, не всем экраном. Размеры приближены к MainMenuLogoLayout, точное совпадение не подтверждено. Индикатор и выбор Online не изменены. PASS: баннер сверху, без растяжения, загрузка и переход сохранены. FAIL: полноэкранный баннер, обрезка или регрессия запуска. Компиляция и fixture не выполнены.

1.3.21: игрок отклонил 1.3.20 (вступительные экраны вернулись, баннер слишком мал). Контроллер восстановлен из подтверждённого 1.3.19, заменён только AspectRatioFitter на явное верхнее позиционирование с ограничением ширины 48% и высоты 36% Canvas, сохранением пропорций и перерасчётом при изменении размеров. Точное совпадение с меню не доказано; причина возврата вступительных экранов не установлена. Компиляция и fixture не выполнены.

RV-STARTUP-01, 1.3.22: скриншоты игрока показывают ширину видимого баннера 39% вместо 53,5%, высоту 33% вместо 46%. Увеличены ограничения прямоугольника до 66% ширины и 50% высоты с учётом прозрачных полей PNG; отступ 3,8%. Загрузка текстуры отложена до Update, чтобы ошибка брендинга не уничтожала overlay; максимальный sortingOrder, диагностика кадра и сцены создания. Причина появления intro не доказана. PASS: Zeekerss/Warning не видны, баннер совпадает с меню, переход без задержки; Unity splash допускается. FAIL: возврат intro, скачок размера, зависание. Цвет и точное совпадение не подтверждены. Компиляция и fixture не выполнены.

RV-STARTUP-01, 1.3.23: игрок принял геометрию 1.3.22, но отметил оранжевый оттенок и оставшиеся intro. Экспериментальный tint RawImage (1, 0.08, 0.35, 1), без изменения PNG, геометрии, меню или таймеров. Причина цветового отличия не установлена. PASS: визуальное совпадение красного оттенка, без регрессии размера/загрузки; FAIL: заметное отличие или регрессия. Лог tint/colorSpace. Intro остаётся открытой задачей. Компиляция и fixture не выполнены.

RV-STARTUP-01, 1.3.24: оформление 1.3.23 принято игроком. Отдельный BepInEx plugin EarlyStartup в той же DLL без зависимостей от gameplay mods читает существующий AutoSelectOnline и создаёт overlay раньше RuntimeFixes; RuntimeFixes зависит от EarlyStartup. Геометрия, цвет и индикатор не изменены. Это попытка раннего визуального перекрытия, не удаление штатных intro или их таймеров. Порядок относительно остальных plugins не гарантирован. PASS: Zeekerss/Warning не видны, меню доступно, false сохраняет ручной режим. FAIL: intro видны, overlay зависает или ручной режим перекрыт. Unity splash допускается. Нужен свежий LogOutput.log с early bootstrap, shown, closed. Компиляция и fixture не выполнены.

RV-STARTUP-01, 1.3.25: игрок подтвердил сохранение intro в 1.3.24. Экспериментальное WinForms окно в PR-only launcher до запуска копии игры, передача после WaitForEndOfFrame в InitSceneLaunchOptions с готовой текстурой, закрытие при terminal log, Escape, выходе процесса или 145s. Не доказано отображение поверх exclusive fullscreen; штатные intro и таймеры не удалены. PASS: intro не видны, переход без заметного скачка, меню доступно; FAIL: окно перекрывает меню, intro видны, зависание. Компиляция, fixture и Windows runtime не выполнены. Не готово к merge.

RV-STARTUP-01 / 1.3.26: player reports flashing external splash, original logos, then internal splash in 1.3.25. Remove external WinForms window and render handoff; retain Unity splash geometry and tint. Intro suppression remains unresolved pending actual startup scene/assembly evidence. Static removal check only; compile and fixture not executed. Not ready to merge.

RV-STARTUP-01 / 1.3.27: PR-only launcher applies exact SHA-256 guarded native PlayerSettings splash candidate to a fresh physical game copy; three entries reduced to one, photosensitivity warning printed before launch. Candidate bytes verified offline in Python; PowerShell, compilation, repeated fixture and Unity runtime not verified. PASS: developer logo and original warning absent, CEGA appearance unchanged, menu available. FAIL: startup failure, unexpected logos, flicker or menu regression. Collect isolated LogOutput.log and Player.log on failure. No production integration or merge approval.

RV-STARTUP-01 / 1.3.28: игрок подтвердил отсутствие Zeekerss и Warning в 1.3.27, но остался чёрный экран. Добавлены ограниченные Startup.Timing события first_update, first_canvas_callback, native_finished_observed, first_end_of_frame с elapsedMs и frame. Это наблюдение managed lifecycle, не доказательство видимости или ускорения. Бинарный патч, оформление и Online неизменны. PASS диагностики: события доступны в новом LogOutput.log, меню и оформление без регрессии. FAIL: ошибка запуска, возврат intro, зависание или отсутствие диагностических событий. Нужен также Player.log и измерение чёрного экрана игроком. Компиляция и fixture не выполнены; сокращение задержки не реализовано.

RV-STARTUP-01 / 1.3.29: эксперимент только в изолированном профиле: проверенные SHA256 исходных Unity ресурсов, Sprite 3412 / Texture2D 48, BC1 424x424, замена 89888 байт resS по смещению 8274480; PlayerSettings сохраняет Unity и добавляет CEGA вместо Zeekerss, запрошенная длительность 45 секунд (возможен clamp Unity). Warning исключена, предупреждение в консоли сохранено. Canvas и Online неизменны. PASS: CEGA видна после Unity без чёрного промежутка или мерцания, меню доступно; FAIL: регрессия, чёрный экран, неверная текстура или ошибка. Нужны Player.log, LogOutput.log и наблюдение игрока. SHA256 кандидата PlayerSettings проверен Python; PowerShell, BC1 C# компиляция, fixture и runtime не проверены. Не является ускорением загрузки и не готово к merge.

RV-STARTUP-01 / 1.3.30: игрок подтвердил нативный CEGA и короткую допустимую паузу, но отметил различие качества, цвета и положения. Изолированный эксперимент RGBA32 2048x2048, append 16 MiB, исходные stream bytes сохранены, Texture2D и Sprite metadata SHA256 проверены Python; физическая геометрия Sprite сохранена, цветовая коррекция эмпирическая. Верхнее позиционирование не реализовано; Canvas/menu/Online unchanged. PASS: native logo sharper, color closer, no startup regression; FAIL: missing logo, corruption, delay or menu regression. Compile, PowerShell fixture and runtime pending; not merge-ready.

RV-STARTUP-01 / 1.3.31: игрок подтвердил улучшение качества 1.3.30, просит убрать fade/black gap. Managed banner begins centered at approximate native width 43.6% (height cap), holds 150 ms after first branding end-of-frame, eases to existing top layout over 650 ms without alpha animation. Native RGBA and PlayerSettings unchanged; native fade and black gap not fixed. PASS: no abrupt managed geometry jump, no menu regression; record remaining fade/gap separately. Collect Player.log and LogOutput.log first_branding_end_of_frame. Compilation/fixture/runtime pending.

RV-STARTUP-01 / 1.3.32: игрок наблюдал центр, fade, повтор центра, загрузку в 1.3.31. Удалена промежуточная анимация; после первого branded end-of-frame, если native splash ещё активна, запрашивается StopImmediate однократно. Если уже завершена, лог native_handoff_already_finished; иначе native_handoff_stop_requested (не доказательство видимости). Native PlayerSettings, RGBA, menu, Online unchanged. PASS: no fade/black gap and no repeated logo; FAIL: gap/fade or regression. Collect Player.log and LogOutput.log. Native positioning not solved; compile and fixture not run, runtime pending.

RV-STARTUP-01 / 1.3.33: log 1.3.31 shows native_finished_observed at first Update, 1.980 s before first_branding_end_of_frame. Controlled duration experiment 120 s instead of 45 s, exact candidate SHA256 reproduced from original binary in Python; early Awake native state logged, existing one-shot StopImmediate retained. Unity may clamp duration or defer managed frames; no guarantee of eliminating fade, may increase startup time. PASS: no fade/gap, no increased startup delay, menu accessible. FAIL: already_finished, increased delay, fade/gap or regression. Collect Player.log and LogOutput.log. Compile/fixture/runtime not verified. No release.

RV-STARTUP-01 / 1.3.34: игрок подтвердил улучшение 1.3.33, просит поднять начальный логотип. Native RGBA encoder shifts artwork upward by min(available top padding, 18% of texture height), preserving scale, color and sprite metadata. Duration and managed handoff unchanged. PASS: native logo higher without clipping, transition no worse, menu accessible. FAIL: clipping, wrong position, fade regression or startup error. Exact screen alignment unverified; compile/fixture/runtime pending. Collect screenshot and logs.

RV-STARTUP-01 / cleanup: player requested stopping experiments and removing test files before production. Removed RUN-STARTUP-TEST.cmd and app/Test-Startup.ps1. Managed startup code retained. Native PlayerSettings and RGBA patch existed only in removed test script (recoverable at d51d2de44f921ca9290de2f082388ba7c7eb9914); standard installer does not apply it. Production native splash parity remains blocked; no release or merge performed. Final 1.3.34 runtime acceptance and fixture checks not recorded.

## RV-COMPAT-SHOP — Ёлка и подарки

1.132: в журнале CEGA Christmas записываются совпадения ключевых слов и связи с глаголами, включая цену и признак unlockable. Проверка выполняется один раз после появления терминала. Число связей не подтверждает успешную покупку.

Ожидается WAITING_GAMEPLAY_LOGS. На хосте и клиенте ввести chr, red, blue, yellow, tall, купить ёлку и подарок, дождаться доставки и проверить сохранение после перезапуска. PASS: нужные предметы доступны, цена 10, доставка и сохранение работают у обоих. FAIL: неверный предмет, цена, отсутствие команды или доставки. Собрать LogOutput.log обоих игроков, особенно строки Christmas shop.
## RV-COMPAT-CODEREBIRTH — CodeRebirth

При открытии меню в журналах 25 и 28 декабря BetterCooldownTrigger обращался к отсутствующему раунду. Проверить создание и уничтожение моделей в меню, затем работу ловушки и телепортацию игрока в раунде.

1.6.9 использует стабильную DawnLib. Ссылки DLL на неё проверены статически. Пакет deprecated, заявлен для v80. Статус WAITING_GAMEPLAY_LOGS. На v81 проверить подключение хоста и клиента, регистрацию луны, предметов и врагов, появление погоды и повторную загрузку сохранения. PASS: контент совпадает, подключение и сохранение работают. FAIL: ошибки загрузки, сетевые исключения или расхождение контента. Собрать LogOutput.log обоих игроков. Версии 1.6.10–1.6.11 требуют конфликтующую DawnLibExperimental.

## RV-COMPAT-ARACHNID-JETPACK

Статически найдены общие цели SandSpiderAI и JetpackItem у новых и существующих модов. Игровая проверка ожидается. На хосте и клиенте проверить паутину и коконы, столкновение с пауком, полёт, посадку и сигнал ранца с улучшениями LGU. PASS: управление и состояние совпадают у игроков, нет повторных исключений Harmony. FAIL: зависание, ложная смерть или рассинхронизация. Собрать LogOutput.log обоих игроков.

## RV-COMPAT-SCOPHOBIA — Scopophobia

Проверить на хосте и клиенте появление картины, реакцию SCP-096 на взгляд, выбор цели, повторный вход и смену камеры. Проверить регистрацию причины смерти и отсутствие повторных сетевых ошибок. Отдельно проверить killbind. PASS: цель и поведение совпадают у обоих игроков. Собрать LogOutput.log обоих игроков.

## RV-COMPAT-FLASH-SCRAP — Фонарики и лом

На хосте и клиенте проверить разряд и заряд фонарика, яркость у другого игрока и фонари на шлеме. Проверить появление, сканирование, подбор, продажу и сохранение предметов ImmersiveScrap. PASS: яркость и стоимость совпадают, предметы сохраняются, повторных ошибок нет. Собрать LogOutput.log обоих игроков.

## RV-COMPAT-SYMBIOSIS — Symbiosis

На хосте и клиенте проверить использование вещей жуками-лутерами, освобождение гнезда и выпадение вещей после смерти. PASS: состояние совпадает у игроков, предметы доступны для подбора, нет повторных ошибок. Собрать LogOutput.log обоих игроков.

## RV-COMPAT-BRACKEN — SnatchinBracken

Архив 1.136 содержит 23 сессии хоста и клиентов. В нём есть клиентские предупреждения о серверном авторитете NetworkTransform. События привязки в отфильтрованную выгрузку не попали. Причинная связь с Бракеном не установлена.

В SnatchinBracken 1.5.4 проверены точки PrepForBindingServerRpc, BindPlayerServerRpc, AddBindingsClientRpc, UnbindPlayerServerRpc, RemoveBindingsClientRpc и UpdatePosition. Последний напрямую меняет transform.position игрока. CEGA наблюдает вызовы и состояние словаря привязок. Игровая механика и RPC не изменены.

При включённой пользователем отправке диагностики в ErrorsOnly сохраняются Bracken.Binding, Bracken.DragSample и Bracken.NetworkWarning. Снимок движения не чаще одного раза в две секунды на Бракена. Поля содержат локальные сетевые ID объектов, позиции, дистанцию, роль, состояние привязки и предмета. Эти ID не являются Steam ID. Предупреждение связывается по стеку только при наличии имени мода. При совпадении по времени оно помечено recent_unattributed.

Проверка: хост и клиент записывают одну попытку захвата, движение, освобождение или смерть. Сопоставить op, stage, bound, authority и позиции. При ошибке приложить также LogOutput.log и Player.log обеих сторон. Отсутствие события или стека не доказывает причину. Runtime: WAITING_GAMEPLAY_LOGS.

### RV-CAT-SHLYOPOK — Шлёпок вместо Maxwell

25.12.2026 в журнале хоста есть `stage=applied action=maxwell_visual` и два исключения при загрузке старых котов NeedyCats. В NeedyCats 1.2.5 индекс, равный длине списка, теперь запускает штатный выбор имени. Сравнить старое сохранение и новый слот. Запись о применении модели не подтверждает звук или анимацию.

Внешность V6 установлена на анимируемую сетку Maxwell из LethalThingsReloaded. NeedyCats больше не получает дополнительные имена и модели. Музыка, танец на полу, поза в руках, звуки и переключение остаются штатными для Maxwell.

Implementation: CODE_FIXED (замена сетки и материала, создание Maxwell через F8); fixture: Shlyopok.Tests.ps1 и PluginIntegrity.Tests.ps1; telemetry: Shlyopok.Result с action=maxwell_visual, PARTIAL; runtime: WAITING_GAMEPLAY_LOGS.

Проверить у хоста и клиента естественный Maxwell и создание через F8. На полу проверить танец с музыкой, затем подобрать, передать и сбросить предмет, переключить музыку клавишей Q. Проверить положение в руках, блеск и отсутствие перекрытия камеры. Обычные коты NeedyCats должны остаться прежними. Сохранить корабль, загрузить слот и повторно подключить клиента. PASS — модель, танец и управление видны у обоих игроков, Maxwell остаётся одним предметом, сохранение загружается. FAIL — виден старый Maxwell, модель перекрывает камеру, потеряна анимация или звук, появляются ошибки загрузки. Взять LogOutput.log хоста и клиента. Старые сохранённые варианты Шлёпка в NeedyCats могут получить случайное штатное имя при загрузке.
