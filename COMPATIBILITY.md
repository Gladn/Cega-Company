# Cega Company 1.05 — совместимость

Проверено 2026-12-13 на DLL установленной Lethal Company v81. Игра при подготовке не запускалась и не изменялась.

## Изменения

- MaskFixes 1.6.3, EnemySoundFixes 1.9.23, CullFactory 2.1.0, AdditionalNetworking 2.4.1, SmartEnemyPathfinding 0.0.4 добавлены.
- LCMaxSoundsFix 1.2.0 уже был зависимостью: оставлен один экземпляр, теперь записан основным пакетом.
- Все 106 прежних пакетов сохранены с прежними версиями. Итог для 1.02: 115 пакетов Thunderstore и три локальных плагина CEGA.

## Устранённые пересечения

| Сочетание | Решение |
| --- | --- |
| MaskFixes + LethalIntelligence + SmartEnemyPathfinding | В MaskFixes выключены Patch Roaming Behavior и Patch Hiding Behavior. Сохранены исправления конверсии и внешности. |
| MaskFixes + StarlancerAIFix + MaskedInvisFix | MaskFixes сам отключает EnableEnemyMesh-патч при StarlancerAIFix. MaskedInvisFix исправляет другой метод SetVisibilityOfMaskedEnemy. Он сохранён. |
| MaskFixes + прежний профиль радара | Spin on Radar=false; мимики не получают обратно вращающуюся отметку. |
| SmartEnemyPathfinding + PathfindingLagFix | Оба используют один PathfindingLib 2.4.1. GlobalRoaming=false; собственный AI LethalIntelligence сохранён. |
| AdditionalNetworking + Boombox Controller | У AdditionalNetworking выключен Item state/Boombox. Музыка Minecraft остаётся независимой. |
| AdditionalNetworking + стоимость лута | SkipVanillaGrabbablesSync=false: стандартный механизм не вырезается. |
| CullFactory + камеры и интерьеры | PortalOcclusionCulling, без принудительного включения на проблемных картах и без дополнительного ограничения дальности. Авторские исключения и fallback portals сохранены. |

Это настройки для уменьшения пересечений. Они не подтверждают совместную работу всех ветвей AI при запуске.

## Найденный старый баг казино

В LethalCasino 1.1.3 оставались два обращения к API, удалённому в v81:

- CheckModConflicts → MenuManager.DisplayMenuNotification. Имеющийся Casino_v81_Patch уже обходил вызов этой проверки.
- Roulette.UpdateLocalPlayerBetHUD → HUDManager.loadingDarkenScreen. Имеющийся патч это не покрывал.

Compatibility.ps1 при сборке проверяет SHA256 исходной DLL и исправляет эти два метода: убирает выключение удалённого затемняющего изображения и старое предупреждение меню. Код остальных 538 методов сохранён. Скачанный ZIP в package-cache не изменяется. Неизвестная DLL отклоняется до изменения. Отдельный Casino_v81_Patch сохранён.

## Результаты проверки

- Полная сборка с реальными архивами и ассетами прошла.
- 105 уникальных GUID плагинов; все 60 объявленных обязательных зависимостей плагинов удовлетворены.
- 10240 обращений всех управляемых DLL в plugins к API игры/HDRP и явных целей Harmony разрешены; неразрешённых — 0. Для старых ссылок DunGen использована тестовая копия game assembly с действующим DunGenReferenceFixer.
- Проверено отсутствие дублирующихся имён preloader-сборок.
- Проверены автообнаружение игры, установка с резервной копией и откат на тестовой папке.
- Lite ZIP содержит актуальный список модов; package-cache, Cache/AssetBundles и скачанная музыка исключены.

Не проверены запуск и применение всех transpiler во время игры, загрузка сохранения, полный цикл квоты, превращения и лифты мимиков, рулетка, новые интерьеры, все камеры CullFactory, сетевое лобби, звук и FPS. Для этого нужен запуск одинаковой Cega у участников. Статическая проверка не гарантирует отсутствие конфликтов Harmony.

## Источники

[MaskFixes](https://thunderstore.io/c/lethal-company/p/ButteryStancakes/MaskFixes/), [CullFactory](https://thunderstore.io/c/lethal-company/p/fumiko/CullFactory/), [SmartEnemyPathfinding](https://thunderstore.io/c/lethal-company/p/Zaggy1024/SmartEnemyPathfinding/), [AdditionalNetworking](https://thunderstore.io/c/lethal-company/p/mattymatty/AdditionalNetworking/). Настройки сверены с метаданными и IL скачанных DLL, зависимости — с manifest.json и фактически собранными плагинами.
## Установщик Cega Company 1.01
Состав модов и локальное исправление казино сохранены. Добавлены консольное меню, маркер установленной версии, резервное удаление и обновление через GitHub Releases с SHA256. Полная сборка без изменения установленной игры прошла. Проверки новых действий на тестовых папках описаны в README.

## Дополнения 1.02

Добавлены AbandonedCompanyAssetsFork 0.17.2, LethalThingsReloaded 0.11.9, FearOverhauledFORK 1.1.3 и HatLib 0.0.7. Все 111 пакетов 1.01 сохранены. DawnLib 0.9.26 уже удовлетворяет новым требованиям.

Проверены новые DLL, реестры .duskmod и AssetBundle. FearOverhauled при обычных настройках записывает стандартные значения movementSpeed/sprintTime/climbSpeed; соответствующие Speed changes/Stamina changes/Climb speed changes выключены. Поэтому мод не должен сбрасывать эти параметры BetterStamina и улучшений персонажа. Adrenaline=true, No stamina loss from jumping=false. Изменение восстановления выносливости от страха активно.

Цены, веса предметов и врагов оставлены авторскими. Сетевое поведение новых предметов, их сохранение, страх в игре и влияние на FPS ещё требуют игрового теста.

## Дополнения 1.04

CompanyRnD 0.5.3 и Contracted 1.0.8 включены с ассетами и обязательными Y4NGZCore 1.0.19 / Y4NGZInteractions 1.1.1. Все 115 пакетов предыдущей версии сохранены; текущий итог — 119 пакетов Thunderstore и три локальных плагина. Проверены 789 ссылок новых DLL на API присутствующих модов и библиотек: неразрешённых нет.

CompanyRnD использует авторскую экономику исследований. Его эффекты могут складываться с Lategame Upgrades. Contracted интегрирует задания LGU, поэтому Suppress LGU Contract Shop=true предотвращает отдельную покупку с перезаписью задания. Quota/Enabled=false отключает его отдельную формулу и штрафы квоты. Награды по риску D/C/B/A/S: 60/60/80/100/120 кредитов; штрафы: 20/20/30/40/50 кредитов. Остальные настройки событий авторские.

Проверка API и объявленных зависимостей не подтверждает совместное поведение исследований, предметов, контрактов, отчёта BetterEXP/Coroner, сохранений и сети во время игры. Установленная игра при подготовке не менялась.

## Дополнения 1.05

Добавлены TooManyEmotes 2.3.17, Ship Comms 1.1.8, Poltergeist 1.2.12 и Poltergeist Possession 1.0.0. Все 119 прежних пакетов сохранены. Новый итог — 123 пакета Thunderstore и четыре локальных плагина. Проверены 157 ссылок новых DLL на доступные API библиотек без ошибок.

Poltergeist: DefaultToVanilla=true сохраняет прежнее наблюдение после смерти; Q переводит в призрака. Локальный CEGA Ghost Compatibility 1.0.0 блокирует восемь обработчиков FPSSpectate/SpectateEnemies только когда vanillaMode=false и camControllerActive=true. Проверены соответствующие поля и методы в реальных DLL, скомпилирована и проверена логика выбора режима. Runtime-применение Harmony и камеры в самом лобби не проверены.

Possession сохраняет авторский список запрещённых существ, дополненный MaskedPlayerEnemy: отдельный компонент AI LethalIntelligence не является стандартным EnemyAI, на который рассчитано вселение. Доступны остальные разрешённые виды; специальное поведение модовых врагов не гарантируется.

TooManyEmotes: музыка идёт от персонажа (DisableBoomboxRequirement=true). OverrideStopAndStareDuration=false уменьшает вмешательство в AI мимиков; AlwaysEmoteOnFirstEncounter=false убирает гарантированную эмоцию при встрече. Текущие голосовые и фоновые музыкальные системы сохранены. Ship Comms оставлен с авторскими ценами и настройками; синхронизация речи требует теста реальных микрофонов и лобби.
