# CEGA Diagnostics

Сервис принимает ошибки, снимки катки и отчёты статистики. Имена, Steam и IP не хранятся. Игроков отличает PeerId, токен установки привязан к нему. Катки без активности старше 3 дней удаляются. Меню не вытесняет игровые сессии из лимита 40. Состояние процесса пишется в stdout и попадает в `app-logs`. Отчёты игроков туда не копируются.

Адрес машины, пароли и ключи в этот репозиторий не входят. Игроки отправляют отчёты на `https://cega-company.glladn.xyz`. На машине этот адрес слушает порт 443 и передаёт запросы локальному сервису `127.0.0.1:8787`. Порт 443 открыт только для сетей Cloudflare.

Отправка выключена по умолчанию. Пункт 9 установщика передаёт отдельный пароль диагностики как Bearer в `POST /api/v1/diagnostics/activate` и сохраняет полученный токен установки в профиле Windows. Пароль на сервере хранится в `private/diagnostics-enrollment-password`. Настройка отправки хранится в `%LOCALAPPDATA%\CEGA Company\Preferences.json`.

Схема и Swagger: `/api/v1/openapi.json` и `/api/docs`. `/api/v1/health` проверяет процесс, `/api/v1/health/ready` проверяет SQLite. Оба не требуют токена.

## Кеш модов

Установка через CEGA API запрашивает `/api/v1/package-cache/<ключ>/package-cache.zip` и соседний файл `package-cache.zip.sha256`. Ключ вычисляет `Get-CegaPackageCacheKey` из `app/source/PackageCache.ps1` по идентификаторам из `MODS-LOCK.txt`, исключая встроенный голосовой пакет `Y4NGZ313-Y4NGZContent`.

Пароли задаются в `/opt/cega-diagnostics/private/package-cache.env`. Для чтения используется `CEGA_CACHE_DOWNLOAD_PASSWORD`, для публикации `CEGA_CACHE_UPLOAD_PASSWORD`. Оба передаются в заголовке `Authorization: Bearer …` и состоят из 64 строчных шестнадцатеричных символов.

Загрузка идёт через `PUT /api/v1/package-cache/<ключ>/upload` порциями до 16 МиБ. Заголовки `Upload-Offset`, `Upload-Length` и `X-Archive-SHA256` задают смещение, полный размер и SHA-256 целого ZIP. `HEAD` на том же маршруте возвращает смещение для продолжения. После последней части API проверяет SHA-256 и публикует ZIP вместе с контрольной суммой. ZIP должен содержать пакеты по путям `package-cache/<идентификатор>.zip`. Опубликованный ключ защищён от перезаписи.

## CI

Push в `main`, который меняет этот каталог или workflow, прогоняет тесты, публикует образ и выкладывает его. Pull request только тестируется. Ручной запуск с параметром `deploy` делает то же самое из `main`.

## Локальная проверка

```powershell
npm test
```

Токены создаются на сервере при первой выкладке и лежат в `private/`, этот каталог не коммитится.

Секреты окружения `diagnostics`:

- `CEGA_DIAGNOSTICS_DEPLOY_HOST`
- `CEGA_DIAGNOSTICS_DEPLOY_KEY`
- `CEGA_DIAGNOSTICS_DEPLOY_KNOWN_HOSTS`

Ключ вызывает только `deploy/ci-deploy.sh`. Корневой ключ в секреты не кладётся. На машине уже лежат `deploy/compose.yml`, `deploy/nginx.conf` и этот скрипт в `/opt/cega-diagnostics`.
