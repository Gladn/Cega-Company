# ТЗ: Baboon Hawk — проверка голосовой реакции и устранение дефекта

Статус: INSUFFICIENT_EVIDENCE. Связь с RV-BABOON-01, E.13.1. Причина не установлена.

## Инцидент
Одиночный Baboon Hawk атаковал говорящего игрока. Записи голоса присутствовали, но это не доказывает поступление сигнала в AI. По предварительному анализу три mono WAV 48 kHz имеют длительности 2.14/5.82/5.96 с, RMS 0.0714/0.1212/0.1094. Синхронизация с атакой неизвестна.

## Цель
Проследить цепочку Dissonance → voice sample → eligibility → threat/pack decision → authoritative AI → NavMesh → фактическое движение. Устранить подтвержденную причину, не менять баланс до получения доказательств.

## Работы
1. Зафиксировать HEAD, версию игры/мода, конфигурацию, host/client, ownership, Harmony patches. Проверить актуальный CEGABaboonVoice.cs и vanilla AI; не считать старый аудит доказательством текущего дефекта.
2. Проверить readiness Dissonance, local/remote speaking и amplitude, нормализацию, частоту sampling, сопоставление player/client ID (включая host ID 0), исключение walkie-talkie. WAV pipeline не считать AI pipeline.
3. Проверить eligibility: дистанция, валидность игрока, живой/мертвый, пороги, strongest eligible voice, размер стаи и его семантику, fear/threat, память угрозы 3 с. Проверить переход из attack в retreat и обратный переход после истечения памяти. Одиночный моб не обязан быть абсолютно безопасным; сохранять контекстную модель угрозы.
4. Проверить authoritative ownership, порядок Harmony/vanilla AI, перезапись destination/state/speed, NavMesh pending/partial/invalid/complete, фактическое перемещение и восстановление baseline speed. Не вводить второй AI controller. Сохранить cooldown маршрутизации и идемпотентность восстановления скорости.
5. Добавить ограниченную агрегированную диагностику: readiness, local/remote samples, speaking, amplitude/distance buckets, accepted/denied reasons, pack/fear/threat/threshold, mood transitions, ownership, path requests/status, observed displacement, pace restoration. Корреляция по round/enemy/player и монотонному времени. Без raw audio, транскриптов, секретов; без per-frame log spam.
6. Исправить только доказанный дефект; отдельно документировать предлагаемые изменения баланса. Не подбирать пороги по RMS WAV без калибровки runtime amplitude.

## Проверки
Сохранить существующие NB-T1–5; сверить их с актуальным реестром. Дополнительные сценарии (идентификаторы предварительные, проверить коллизии):
- NB-T6: host solo, ID 0, локальная речь.
- NB-T7: remote client speech, authoritative owner.
- NB-T8: одиночный моб, тишина vs речь при одинаковых условиях.
- NB-T9: стая, аналогичный контролируемый тест; проверить влияние pack size.
- NB-T10: тихая/громкая речь, границы distance/amplitude.
- NB-T11: walkie-talkie, мертвый/невалидный игрок, отсутствие readiness.
- NB-T12: несколько говорящих, выбор strongest eligible voice.
- NB-T13: атака до начала речи, переход состояния и память 3 с.
- NB-T14: pending/partial/invalid/complete path, vanilla overwrite, ownership change, фактическое движение.
- NB-T15: прекращение речи, восстановление скорости, повторные циклы, despawn/reset и нагрузка.

## Acceptance criteria
- Для каждого сценария зафиксированы build SHA, конфигурация, ожидаемый и наблюдаемый результат, коррелированные логи.
- Видно, почему голос принят/отклонен, какое решение принято и исполнено ли оно. Наличие записи само по себе не PASS.
- Подтвержденная причина воспроизводится до исправления и не воспроизводится после; регрессии pack model, walkie exclusion, threat memory, route cooldown и speed restoration отсутствуют.
- Нет новых per-frame allocations/неограниченных коллекций, логов или path requests; сравнить CPU/GC/path request rate с baseline в одинаковом сценарии.
- Build и доступные автоматические тесты проходят; runtime PASS только при наличии фактических игровых доказательств. При отсутствии данных оставить INSUFFICIENT_EVIDENCE.
- Отчет: root cause, diff, тестовая матрица, evidence references, остаточные риски.

## Ограничения
Этот PR содержит только ТЗ. Не запускать игру, не выполнять production deployment, merge или release в рамках подготовки ТЗ. Runtime-проверки — отдельный согласованный этап. Не публиковать WAV или приватные логи. Не считать гипотезы установленной причиной.
