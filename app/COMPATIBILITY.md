# Совместимость модов

| Сочетание | Как настроено в CEGA |
| --- | --- |
| LethalIntelligenceExperimental, SmartEnemyPathfinding и MaskFixes | Экспериментальный ИИ отвечает за поведение мимиков. Пересекающиеся правки перемещения и укрытий в MaskFixes выключены. MaskedInvisFix исправляет отдельный вызов видимости. |
| SkinwalkersCompat и Ship Comms | Подражание голосу использует отдельный пространственный источник и паузы CEGA. Корабельная связь работает по своим правилам. Слышимость одновременных реплик проверяется в лобби. |
| Minecraft Background, SkinwalkersCompat и LETHALRESONANCE | CEGA меняет уровни собственного фона и усиление записанных реплик. Микшер и штатные звуки монстров остаются под управлением игры и звуковых модов. Voice chat приглушает только фон Minecraft. Баланс с новыми эффектами нужно оценить в лобби. |
| Wider Ship, 2 Story Ship, ShipWindows и Celestial Tint | Упакованы совместные пресеты для расширенного корабля. Для проверки Utility Furniture Pack используйте новый слот. |
| Poltergeist, FPSSpectate и SpectateEnemies | Локальная правка временно отключает конфликтующее управление наблюдением, пока игрок управляет камерой призрака. |
| BetterStamina и FearOverhauledFORK | Штатные правила расхода выносливости оставлены BetterStamina. Правка CEGA ограничивает обработку страха живым локальным игроком. |
| CompanyRnD и Lategame Upgrades | Оба мода входят в сборку. Исследования и покупки CompanyRnD используют отдельные настройки стоимости. |
| Contracted и Lategame Upgrades | Включены контракты Contracted. Его настройки подавляют отдельный магазин контрактов LGU. |
| XUnity.AutoTranslator и Faster Load AssetBundles | Оба пакета включены. XUnity работает с офлайн-словарём, а перенаправление текстовых ресурсов в конфиге выключено. Автор ускорителя перечисляет несовместимость. Детали и сценарий сравнения находятся в [KNOWN-ISSUES](KNOWN-ISSUES.md). |
| ShipInventoryUpdated и Scrap Keeper | Прежняя интеграция удалена автором LGU. Склад применяет собственное правило очистки. Сценарий проверки указан в [KNOWN-ISSUES](KNOWN-ISSUES.md). |
| BasedItemSaving, DawnLib и Matty Fixes | Включена система сохранения предметов DawnLib и обновлена HatLib до 0.0.8. Matty Fixes сохранён. Расстановку на двух этажах, состояние склада и повторный вход проверяйте на отдельном слоте. |
| LethalMoonUnlocks, LethalConstellations и Contracted | Включён режим открытия маршрутов за квоты. У каждой группы разрешён путь к Компании. Совпадение каталога, цен и контрактов у хоста и клиента требует сетевой проверки. |

## Исправления CEGA

- Сборщик применяет правки для казино v81, событий ManuLib и чтения оригинального текста XUnity. Он проверяет ожидаемые версии и формы изменяемого кода.
- CEGA Runtime Fixes проверяет точку телепортации игрока на хосте и ищет свободное место над полом. Для монстров в ловушках учитывается навигационная сетка агента.
- Локальный плагин ограничивает ошибки MoreScreams после исчезновения тела, источника звука или игрока. Также сохранены защиты для метеоров, сканера, костюмов и сетевого подбора предметов.
- Для Contracted поставляется голосовой ресурс Stranger. Кириллический резервный шрифт строится на ПК из установленного системного шрифта.

Обнаруженные ошибки и статусы проверок собраны в [KNOWN-ISSUES](KNOWN-ISSUES.md) и [TESTING](TESTING.md).

## Matty Fixes, ButteryFixes и LethalFixes

Статическая карта охватывает Matty Fixes 1.1.35, ButteryFixes 1.17.26 и LethalFixes 1.3.3. Она содержит 301 объявленную пару «патч — цель». У 13 методов есть цели из нескольких пакетов. Карта отражает метаданные DLL. Действия патчей и условия их работы сверены отдельно. [Полная карта CSV](source/audits/fixes-harmony.csv)

| Метод | Что делают патчи |
| --- | --- |
| `Terminal.TextPostProcess` | Оба префикса обрабатывают `[scanForItems]`. ButteryFixes идёт раньше и поддерживает подсчёт на корабле и за его пределами. В CEGA за команду `scan` отвечает ButteryFixes. В LethalFixes выключен только `Terminal Scan Command`. |
| `GrabbableObject.Start` | Matty Fixes корректирует появление, положение и вращение. LethalFixes регистрирует проводящий металл для грозы и обрабатывает тени источников света. |
| `GrabbableObject.LateUpdate` | Matty Fixes убирает радарную отметку у лута на корабле. ButteryFixes прекращает вращать предмет, когда его держат или он закреплён на другом объекте. |
| `NetworkBehaviour.OnDestroy` | Matty Fixes обновляет отслеживание удалённого лута. LethalFixes убирает уничтоженный предмет из списка целей молнии. |
| `StartOfRound.LoadShipGrabbableItems` | Matty Fixes занимается положением вещей у шкафа. ButteryFixes корректирует названия предметов и восстанавливает состояние доставки из сохранения. |
| `StartOfRound.Start` | Matty Fixes подготавливает кеш и регистрирует предметы. ButteryFixes восстанавливает клиентские признаки уже загруженных предметов. |
| `StartOfRound.SyncShipUnlockablesClientRpc` | Matty Fixes обрабатывает позиции вещей у шкафа после синхронизации. ButteryFixes кеширует контроллер автомобиля. |
| `RoundManager.DespawnPropsAtEndOfRound` | Matty Fixes переносит вышедший за пределы корабля лут. ButteryFixes отмечает сохранённый лут на клиенте. |
| `StormyWeather.LightningStrike` | Matty Fixes сбрасывает геометрию визуальных эффектов. ButteryFixes запоминает точку и время удара. |
| `StormyWeather.Update` | Matty Fixes корректирует положение частиц. ButteryFixes обрабатывает цель молнии внутри корабля. |
| `StormyWeather.OnDisable` | ButteryFixes сбрасывает запись последнего удара, а LethalFixes очищает список металлических предметов. |
| `MenuManager.Start` | Matty Fixes кеширует геометрию предметов. ButteryFixes обрабатывает камеру меню при наличии MoreCompany. |
| `VehicleController.SetCarEffects` | ButteryFixes устраняет одновременный вызов двух шумов. LethalFixes исправляет анимацию рулевого колеса. |

Отдельно выключено `OutOfBounds/spawn_in_furniture` у Matty Fixes. Эта ветка `RoundManager.SpawnScrapInLevel` ищет перегруженный метод v81 без указания параметров. Она вызывала `AmbiguousMatchException` в логах хоста и клиента. Защита от падения предметов за пределы корабля, коррекция вращения и обработка шкафа включены.
