# Отчёт LOG-01–LOG-16

База: `ae6f791`, сборка `1.105`. Релиз не публиковался и сервер не выкладывался: задание это запрещает. Плагин Diagnostics в исходниках `1.4.9`. Игра не запускалась. Профилирование: `not measured`.

| ID | Статус | Что сделано | Чего нет |
|---|---|---|---|
| LOG-01 | CODE_FIXED_RUNTIME_PENDING | Неизменяемая копия контекста `ContextShot.Copy`. Поля события фиксируются в момент `Add`, поздняя смена луны их не переписывает. | Нет подписки на смену сцены, генерацию и disconnect. Секундный опрос остался. |
| LOG-02 | CODE_FIXED_RUNTIME_PENDING | Отдельное поле `stack`, лимит 12288, `stackStatus=not_provided`, если стека нет. Стек логгера не подставляется. | Канал `Application.logMessageReceivedThreaded` не подключён. |
| LOG-03 | INVESTIGATION_REQUIRED | — | Снимок Harmony и сверка с `MODS-LOCK` не снимались. |
| LOG-04 | CODE_FIXED_RUNTIME_PENDING | Текст `Source mesh … is skipped` разбирается в `NavMesh.UnreadableMesh`: имя меша, `isReadable=null`, `reportedUnreadable=true`, `source_skipped`. Два объекта с одним текстом не склеиваются, если задан `ObjectKey`. | Нет перехвата `NavMeshBuilder`. Координаты, caller и completion не выдумываются. Навигация не менялась. |
| LOG-05 | INVESTIGATION_REQUIRED | — | Parenting, RPC и prefab map не расширялись. |
| LOG-06 | INVESTIGATION_REQUIRED | — | PlayDropSFX, голос и предмет мимика не инструментированы. PCM по-прежнему не пишется. |
| LOG-07 | INVESTIGATION_REQUIRED | — | BodyCam, TMP и AssetBundle не получили отдельные события. |
| LOG-08 | INVESTIGATION_REQUIRED | Прежний кольцевой сборщик кадров сохранён. | Breadcrumbs, корреляция operationId и перенос сортировки в worker не делались. |
| LOG-09 | FIXED_AND_TESTED | Fingerprint v2 сохраняет цифры в имени меша и кадр `wrapper dynamic-method`. Occurrence key включает объект и тип. | — |
| LOG-10 | CODE_FIXED_RUNTIME_PENDING | Очередь держит не больше 2000. Detail больше 24 КиБ сжимается с `truncatedFields`. 10000 уникальных ошибок в фикстуре не раздули очередь. | Медленный диск и обрыв сети в этом прогоне не имитировались. |
| LOG-11 | FIXED_AND_TESTED | Сервер принимает schema 1 и 2, режет тип события, бесконечные числа и `__proto__`. Старый пакет без новых полей проходит. | Прод не обновлялся. |
| LOG-12 | FIXED_AND_TESTED | Колонки `event_type`, `schema_version`, `stack`, `detail` добавляются к старой базе. Старая строка остаётся. | Нагрузка на продовой размер базы не измерялась. |
| LOG-13 | CODE_FIXED_RUNTIME_PENDING | ZIP `schemaVersion` 2. Выгрузка и страница сессии отдают новые поля. `complete` по-прежнему значит полноту снимка. | Сквозной HTTP-архив с NavMesh-событием в этом прогоне не собирался. |
| LOG-14 | FIXED_AND_TESTED | Почта, IPv4, Steam64 и угловые скобки чистятся до очереди. Режим Off по-прежнему ничего не берёт. | Отдельный локальный debug mode не добавлялся. |
| LOG-15 | NOT_STARTED | Счётчик отброшенных событий очереди уже был. | Статусы probes и health-события не заведены. |
| LOG-16 | CODE_FIXED_RUNTIME_PENDING | Фикстура клиента и `diagnostics/test/logging.test.js`. Сборка плагина включает `CEGADiagnosticContract.cs`. | CI в этом сеансе не запускался. Runtime-таблица выше заменяет отсутствующие игровые прогоны. |

Команды, которые прошли локально: компиляция и запуск `Diagnostics.Harness` (exit 0), `node --test test/logging.test.js` (2/2). Полный `npm test` после правки хранилища не перезапускался целиком; до неё 17 тестов проходили, падал только новый тест из-за пустого `lockHash`, это исправлено.

NavMesh на Solace не воспроизводился. Виновный мод и координаты меша по-прежнему неизвестны.
