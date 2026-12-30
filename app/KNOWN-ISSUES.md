# Известные проблемы и открытые проверки

Подробные карточки, статусы кода и ожидаемые журналы — в [RUNTIME-VERIFICATION.md](RUNTIME-VERIFICATION.md). Здесь только симптом и стабильный RV ID. Историческая очистка старых персональных отчётов не делается: срок хранения 3 дня.

| Что проверяем | Что известно | RV |
| --- | --- | --- |
| SnatchinBracken: игрок не следует за Бракеном | В архиве 1.136 на 23 сессии есть ошибки авторитета NetworkTransform у клиентов. Связь с привязкой Бракена не доказана. Добавлены события RPC и снимки движения; нужны журналы хоста и клиента. | RV-COMPAT-BRACKEN |
| Повторяющиеся сетевые ID | На v81 исправлена запись хеша префаба до запуска сети. Сравнить `mapHash` и `canonicalHash` хоста и клиента на одном этапе раунда. | RV-NET-01 |
| Память мимиков | Пустые слоты могли постоянно сбрасывать профиль хоста. Проверить накопление повадок и смену профиля при переподключении. | RV-MEM-02 |
| Старые коты NeedyCats | Проверить загрузку сохранения после удаления имени Шлёпка из списка и повторный вход клиента. | RV-CAT-SHLYOPOK |
| Выход из лобби | Проверить сохранение и повторный вход после защиты сетевых вызовов NeedyCats, CruiserImproved и LethalMoonUnlocks. | RV-COMPAT-PARENT |
| Появление лута на v81 | Ветка Matty Fixes для лута в мебели отключена с 1.25. Нужен новый журнал Junk Radar. | RV-COMPAT-JUNK |
| CodeRebirth | Включена 1.6.9 со стабильной DawnLib. Мод устарел и заявлен для v80; работу на v81 и синхронизацию контента нужно проверить. 1.6.11 конфликтует с текущими зависимостями. | RV-COMPAT-CODEREBIRTH |
| ShipLoot | Проверить сумму лута на обоих этажах расширенного корабля и после выгрузки со склада. Границы второго этажа и виртуальный склад в игре не проверены. | RV-COMPAT-SHIPLOOT |
| Сканер | В одной сессии на клиенте не было метки у пива, у хоста — у лопаты. | RV-COMPAT-SCAN |
| Терминал лун | Конструктор OpenLib v81 есть. Команды `constellations`, цены и маршрут после квоты в лобби не сверены. | RV-COMPAT-TERMINAL |
| Атлас TextMeshPro | Найдены экран загрузки и итоговая статистика. Проверить кириллицу в заметках, штрафах и сумме на экране итогов. | RV-COMPAT-TMP |
| XUnity и ускоритель AssetBundle | Совпадающий симптом в журналах CEGA не подтверждён. | RV-COMPAT-BUNDLE |
| Склад и Scrap Keeper | После гибели команды склад и пол могут разойтись. Проверять на отдельном слоте. | RV-SAVE-01 |
| Микрофон и ловушки | Причина пропажи микрофона по старым логам не установлена. | RV-COMPAT-MIC |
| Камера и мимик | Архив v1.115 подтвердил чёрный монитор после смерти (`texture_mismatch`). В экспериментальной ветке исключена надстройка CEGA Body Cam и сохранён OpenBodyCams 3.0.13; проверка в игре не проводилась. | RV-CAM-01 |
| Русский текст | Часть динамических фраз и текстур может остаться на английском. | RV-COMPAT-TEXT |
| Слендермен | Естественный спавн выключен. Видимость, погоня и звук в лобби не сверены. | RV-COMPAT-SLENDER |
| Покупка ёлки и подарков | В пакете 1.0.1 DLL сообщает 1.0.0. SHA-256 установленной DLL совпал с официальной. Явной ошибки регистрации в старом журнале нет. Наличие команд и покупку проверить в игре. | RV-COMPAT-SHOP |
| Новый год | Календарь сверен по коду. Гирлянды, снег и ёлка в лобби не сверены. | RV-COMPAT-SEASON |
| Установщик C# | Если .NET недоступен, установщик переходит на PowerShell. Полная матрица обновлений 1.30–1.62 не пройдена. | RV-COMPAT-INSTALL |
| Галлюцинации и приманки | Каталог шагов — `footstepSurfaces`. Смеха девочки, шёпота, плача и фантомного голоса в v81 нет: это отказ ресурса, не подменённый клип. В 1.153 цепочка использует запись речи напарника при её наличии. У клиента она доступна после воспроизведения существом. Слышимость шагов и всей цепочки в лобби требует игровой проверки. | RV-HORROR-01, RV-BAIT-01 |
| Голосовая библиотека | Общая фраза выбирается на хосте. Слышимость у нескольких игроков и обрыв передачи не проверены. | RV-VOICE-01, RV-VOICE-02 |
| Навмеш и старые ошибки журнала | 21 сообщение о нечитаемой сетке, владелец неизвестен. PlayDropSFX, InvalidParent и RollingGiant не воспроизведены. | RV-NAV-01, RV-COMPAT-PARENT |
| Память в диагностике | `ram=0` в старом архиве не доказывает нулевое потребление. Новые отчёты пишут `unavailable`. | RV-PERF-01 |
| Сцена мимика и лут в руках | Память и падение предмета исправлены в коде. Вид в лобби не сверен. | RV-MEM-01, RV-CARRY-02 |

| Стартовый выбор Online | Игрок подтвердил самостоятельное исчезновение экрана в 1.3.15 спустя несколько секунд; В 1.3.16 игрок подтвердил отсутствие обеих кнопок, но заголовок остался видимым. 1.3.17: игрок подтвердил исправление видимого стартового экрана; длительная загрузка остаётся отдельной задачей. Steam-лобби и ручной режим не проверены. 1.3.18: загрузочная заставка подтверждена игроком; вступительные экраны остались. 1.3.19: игрок подтвердил работу заставки, но баннер слишком большой. 1.3.20: игрок сообщил о возврате вступительных экранов и слишком маленьком баннере. 1.3.21: игрок подтвердил возврат вступительных экранов и недостаточный размер баннера. 1.3.22: игрок принял размер баннера, отметил оранжевый оттенок и сохранение intro. 1.3.23: оформление принято игроком. 1.3.24: игрок сообщил, что intro остались. 1.3.25: экспериментальное внешнее окно только в тестовом лаунчере. | RV-STARTUP-01 |

Выгрузки для сравнения — `BepInEx/LogOutput.log`, `Player.log` и `Player-prev.log`. При сравнении отметьте версию CEGA и роль хоста или клиента. Старые журналы могут относиться к предыдущей установке.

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

## RV-COMPAT-SCOPHOBIA — Scopophobia

Форк 1.3.5 содержит исправления для v81. Автор отмечает возможные проблемы с принудительной смертью игрока (killbind). Сетевая проверка ожидается.

## RV-COMPAT-FLASH-SCRAP — Фонарики и лом

Сетевая синхронизация яркости и появление новых предметов в текущем составе CEGA ожидают игровой проверки.

## RV-COMPAT-SYMBIOSIS — Symbiosis

Последнее обновление Symbiosis заявляло v55, обязательная NuclearLibrary помечена устаревшей. Сетевая проверка на v81 ожидается.

RV-COMPAT-PARENT: в старом журнале выход из RollingGiant дал NullReferenceException в SetCurrentAi. Добавлена защита сетевого менеджера; нужен новый журнал выхода.
