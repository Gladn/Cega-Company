# Cega Company 1.06 — совместимость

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
- 106 уникальных GUID плагинов; все 61 объявленных обязательных зависимостей плагинов удовлетворены.
- 10244 обращений всех управляемых DLL в plugins к API игры/HDRP и явных целей Harmony разрешены; неразрешённых — 0. Для старых ссылок DunGen использована тестовая копия game assembly с действующим DunGenReferenceFixer.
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
## Проверка четырёх сочетаний в 1.06

Проверены фактически собранные DLL: FearOverhauledFORK 1.1.3, BetterStamina 1.5.7, CompanyRnD 0.5.3, Lategame Upgrades 3.14.3, Contracted 1.0.8, Enhanced Monsters 1.4.0, Ship Comms 1.1.8 и SkinwalkersCompat 2.1.5. Названия пакетов и их версии сохранены. Ниже результаты анализа кода, а не испытания сетевого лобби.

| Сочетание | Найдено | Решение |
|---|---|---|
| Fear / BetterStamina | Fear.PostUpdate записывает фиксированные movementSpeed/sprintTime/climbSpeed, если соответствующие опции включены. Обработчик не проверяет локальность, смерть и управление персонажем. | Три опции по-прежнему false. Новый CEGA Fear Compatibility 1.0.0 допускает PostUpdate Fear только для живого управляемого localPlayerController. Update самой игры и обработчики BetterStamina не блокируются. |
| CompanyRnD / LGU | Отдельные системы покупки и исследования; эффекты разрешено складывать. CompanyRnD по умолчанию не умножает цены обычных покупок на размер лобби. GlobalPriceMultiplier=n применяется только к Scope=Global. | PriceMultiplier=1.25, CostCurveBase=2; семь пассивных эффектов явно Individual. Исследования сохраняются после увольнения, как раньше. Это умеренная настройка экономики, а не исправление доказанного бага. Общего потолка эффектов нет. |
| Contracted / Enhanced Monsters | Contracted считает убийства для статистики с защитой CountedHoardingBugs; цель LGU Extermination — уничтожить гнездо. Enhanced Monsters создаёт продаваемый труп на сервере, а не выдаёт контрактные кредиты. | Оба источника награды сохранены: выплата за задание плюс продажа трофея допустимы. Suppress LGU Contract Shop=true и награды 60/60/80/100/120 сохранены. Прямого двойного начисления одной выплаты в проверенном пути не найдено. |
| Ship Comms / SkinwalkersCompat | Skinwalkers включает Dissonance DebugSettings.RecordFinalAudio и читает WAV из Dissonance_Diagnostics. Ship Comms переиспользует живой голос Dissonance, а окружающие звуки воспроизводит отдельными AudioSource. | Изменения не нужны. IsWorldSound исключает CommsUnit, WalkieTalkie, PlayerVoiceIngameSettings и VoicePlayback. Его собственная ретрансляция не становится повторным источником окружающего звука; запись общего микса игры не включается. |

Выносливость: штраф Fear применяется в Update, а BetterStamina измеряет изменение sprintMeter внутри LateUpdate. Поэтому штраф Fear не проходит повторно через множитель BetterStamina в этом пути. Авторские штрафы регенерации Fear (0.005/0.01/0.025/0.0425 шкалы в секунду по стадиям), адреналин и настройки BetterStamina сохранены. Адреналин всё ещё меняет хромоту живого локального игрока; это игровая механика Fear.

CompanyRnD: покупки оборудования подорожали на 25%, стоимость длительности включена в исходную формулу. Последовательные шаги исследования с базовой кривой 2 требуют 1/2/4/8 экземпляров лута, пока для отдельного пути не задан собственный CostCurve. Individual закреплён для Featherfall, Plating, Hushed Steps, Low Profile, Headlamp, Wayfinder и Fog Vision. Специальные собственные эффекты LGU и CompanyRnD не отключены; сложение бонусов остаётся возможным. На старые сохранения не выполняется миграция исследований или кредитов.

Contracted PestControl сначала вызывает KillEnemyClientRpc(false), затем удаляет исходный NetworkObject отдельным шагом; Enhanced Monsters создаёт самостоятельный сетевой трофей. В Contracted нет повторного Kill на шаге Despawn. Это не доказывает поддержку трофеев всех особых существ: Enhanced Monsters должен иметь соответствующий prefab. У самого Enhanced Monsters нет общей защиты от повторного внешнего вызова KillEnemy; такой вызов в проверенном пути Contracted не найден, поэтому дополнительный перехват смертей не добавлен.

Ship Comms может передать звучащую рядом с корабельным микрофоном реплику мимика как окружающий звук — это ожидаемый подслушанный звук. Сам Skinwalkers не записывает выход громкоговорителя обратно из общего игрового микса. Физическая обратная связь через колонки и настоящий микрофон этими проверками не исключается. Синхронизация, дальность и громкость требуют теста хотя бы двух игроков с реальными микрофонами.

Исходник ограничения Fear: source/CEGAFearCompatibility.cs; пересборка: source/Build-FearCompatibility.ps1. Проверка tests/FearCompatibility.Tests.ps1 выполняет восемь состояний скомпилированной политики и сверяет реальную сигнатуру PostUpdate. Runtime-применение Harmony и полный цикл экспедиции не проверены. При обновлении старый BepInEx резервируется, новые локальные плагины и настройки устанавливаются целиком; установленная игра при подготовке не изменялась.

Повторная проверка 1.06: 106 уникальных GUID и 61 обязательная зависимость без пропусков; 10244 обращения к API v81/HDRP и явным целям Harmony и 1000 межмодовых/библиотечных ссылок восьми модов и нового плагина разрешены. Resolver учитывает фактическое имя сборки GoodItemScan, отличающееся от имени DLL.
