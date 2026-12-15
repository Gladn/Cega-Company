const versionResponses = {
  '409': { description: 'Версия новее текущего опубликованного выпуска. Повторите отправку после сверки с GitHub.' },
  '426': { description: 'Для записи требуется текущий выпуск. Ответ содержит requiredVersion.' },
  '503': { description: 'Текущая версия временно не подтверждена.' }
}

export const openApi = {
  openapi: '3.0.3',
  info: {
    title: 'CEGA Company API',
    version: '1',
    description: 'API сборки CEGA Company. Принимает ошибки и снимки катки. Ключ из сборки только регистрирует компьютер. Запись идёт отдельным токеном этой установки. Участники одной катки лежат в одной сессии. Health и эта схема открыты.'
  },
  servers: [{ url: '/' }],
  components: {
    securitySchemes: {
      writeToken: { type: 'http', scheme: 'bearer', description: 'Токен записи игрового клиента.' },
      diagnosticsPassword: { type: 'http', scheme: 'bearer', description: 'Отдельный 64-символьный пароль для включения отправки логов в установщике.' },
      adminToken: { type: 'http', scheme: 'bearer', description: 'Токен чтения журналов. Его нет в сборке.' },
      cacheDownload: { type: 'http', scheme: 'bearer', description: 'CEGA_CACHE_DOWNLOAD_PASSWORD, ровно 64 строчных шестнадцатеричных символа.' },
      cacheUpload: { type: 'http', scheme: 'bearer', description: 'CEGA_CACHE_UPLOAD_PASSWORD, отдельный 64-символьный пароль владельца сервера.' }
    },
    schemas: {
      Error: { type: 'object', properties: { error: { type: 'string' } } },
      Id: { type: 'string', minLength: 8, maxLength: 80, pattern: '^[A-Za-z0-9-]+$' },
      ProductVersion: { type: 'string', pattern: '^(0|[1-9]\\d{0,5})\\.\\d{1,6}$', description: 'Версия сборки из квитанции установки.' }
    }
  },
  paths: {
    '/': {
      get: {
        summary: 'Корень API',
        security: [],
        responses: { '200': { description: 'Имя сервиса и ссылки на health и документацию' } }
      }
    },
    '/api/v1/health/ready': {
      get: { summary: 'База готова принимать отчёты', security: [], responses: { '200': { description: 'SQLite отвечает' }, '503': { description: 'База недоступна' } } }
    },
    '/api/v1/package-cache/latest/status': {
      get: {
        summary: 'Сверить кеш с последним стабильным релизом GitHub',
        description: 'Проверяет набор пакетов в ZIP по списку скачиваемых пакетов из MODS-LOCK.txt опубликованной версии.',
        security: [],
        responses: {
          '200': { description: 'Версия, число пакетов и результат сверки', content: { 'application/json': { schema: {
            type: 'object', properties: {
              version: { $ref: '#/components/schemas/ProductVersion' },
              packageCount: { type: 'integer' },
              state: { type: 'string', enum: ['current', 'missing', 'mismatch'] },
              available: { type: 'boolean' }
            }
          } } } },
          '503': { description: 'Последний релиз, его список пакетов или хранилище кеша недоступны' }
        }
      }
    },
    '/api/v1/package-cache/{lockHash}/status': {
      get: {
        summary: 'Проверить наличие кеша для набора пакетов',
        description: 'Проверяет, что имена и версии пакетов внутри опубликованного ZIP дают запрошенный ключ.',
        security: [],
        parameters: [{ name: 'lockHash', in: 'path', required: true, schema: { type: 'string', pattern: '^[a-f0-9]{64}$' } }],
        responses: {
          '200': { description: 'Результат сверки кеша', content: { 'application/json': { schema: {
            type: 'object', properties: {
              state: { type: 'string', enum: ['current', 'missing', 'mismatch'] },
              available: { type: 'boolean' }
            }
          } } } },
          '429': { description: 'Слишком много проверок' },
          '503': { description: 'Хранилище кеша недоступно' }
        }
      }
    },
    '/api/v1/package-cache/{lockHash}/{asset}': {
      parameters: [
        { name: 'lockHash', in: 'path', required: true, schema: { type: 'string', pattern: '^[a-f0-9]{64}$' } },
        { name: 'asset', in: 'path', required: true, schema: { type: 'string', enum: ['package-cache.zip', 'package-cache.zip.sha256'] } }
      ],
      get: {
        summary: 'Скачать кеш пакетов или его SHA-256',
        description: 'lockHash — SHA-256 отсортированного списка идентификаторов скачиваемых пакетов. ZIP поддерживает докачку через Range.',
        security: [{ cacheDownload: [] }],
        parameters: [{ name: 'Range', in: 'header', description: 'Один диапазон, например bytes=4096- или bytes=0-4095.', schema: { type: 'string' } }],
        responses: {
          '200': { description: 'Запрошенный файл', content: { 'application/zip': { schema: { type: 'string', format: 'binary' } }, 'text/plain': { schema: { type: 'string' } } } },
          '206': { description: 'Диапазон байтов' }, '401': { description: 'Пароль отсутствует или неверен' },
          '404': { description: 'Кеш для этой сборки недоступен' }, '416': { description: 'Неверный диапазон' }
        }
      },
      head: {
        summary: 'Проверить размер файла без скачивания',
        security: [{ cacheDownload: [] }],
        responses: { '200': { description: 'Размер файла в Content-Length' }, '401': { description: 'Неверный пароль' }, '404': { description: 'Файл не найден' } }
      }
    },
    '/api/v1/package-cache/{lockHash}/upload': {
      parameters: [{ name: 'lockHash', in: 'path', required: true, schema: { type: 'string', pattern: '^[a-f0-9]{64}$' } }],
      head: {
        summary: 'Узнать смещение незавершённой загрузки',
        security: [{ cacheUpload: [] }],
        responses: { '200': { description: 'Следующее смещение в Upload-Offset' }, '401': { description: 'Неверный пароль' }, '409': { description: 'Архив уже опубликован' } }
      },
      put: {
        summary: 'Загрузить очередную часть ZIP',
        description: 'Отправляйте части последовательно, каждая до 16 МиБ. Общий предел — 4 ГиБ. После последней части сервер сверяет SHA-256 и ключ пакетов внутри ZIP. Ключ уже опубликованного кеша защищён от перезаписи.',
        security: [{ cacheUpload: [] }],
        parameters: [
          { name: 'Upload-Offset', in: 'header', required: true, schema: { type: 'integer', minimum: 0 } },
          { name: 'Upload-Length', in: 'header', required: true, description: 'Размер целого архива в байтах.', schema: { type: 'integer', minimum: 1, maximum: 4294967296 } },
          { name: 'X-Archive-SHA256', in: 'header', required: true, schema: { type: 'string', pattern: '^[a-f0-9]{64}$' } }
        ],
        requestBody: { required: true, content: { 'application/octet-stream': { schema: { type: 'string', format: 'binary' } } } },
        responses: {
          '201': { description: 'Проверенный архив опубликован' }, '204': { description: 'Часть записана, следующее смещение в Upload-Offset' },
          '400': { description: 'Ошибочные заголовки' }, '401': { description: 'Неверный пароль' },
          '409': { description: 'Неверное смещение, другая загрузка или кеш уже опубликован' },
          '413': { description: 'Превышен размер' }, '422': { description: 'Хеш или формат ZIP не совпал' }
        }
      }
    },
    '/api/v1/health': {
      get: {
        summary: 'Проверка живости',
        security: [],
        responses: { '200': { description: 'Сервис принимает запросы', content: { 'application/json': { schema: { type: 'object', properties: { ok: { type: 'boolean', example: true } } } } } } }
      }
    },
    '/api/v1/diagnostics/installs': {
      post: {
        summary: 'Зарегистрировать компьютер и получить токен записи',
        security: [{ writeToken: [] }],
        responses: { '201': { description: 'Токен этой установки' }, '401': { description: 'Нет ключа регистрации' }, '409': { description: 'Установка уже зарегистрирована' } }
      }
    },
    '/api/v1/diagnostics/activate': {
      post: {
        summary: 'Включить отправку логов из установщика',
        security: [{ diagnosticsPassword: [] }],
        requestBody: { required: true, content: { 'application/json': { schema: { type: 'object', required: ['installId', 'peerId'], properties: {
          installId: { $ref: '#/components/schemas/Id' },
          peerId: { $ref: '#/components/schemas/Id' }
        } } } } },
        responses: {
          '201': { description: 'Токен этой установки', content: { 'application/json': { schema: { type: 'object', properties: {
            uploadToken: { type: 'string', pattern: '^[a-f0-9]{64}$' }
          } } } } },
          '401': { description: 'Неверный пароль диагностики' },
          '409': { description: 'Установка уже зарегистрирована' },
          '429': { description: 'Слишком много попыток' }
        }
      }
    },
    '/api/v1/diagnostics/version': {
      get: {
        summary: 'Версия сборки, от которой API принимает логи',
        security: [],
        responses: {
          '200': { description: 'Текущий стабильный выпуск GitHub', content: { 'application/json': { schema: {
            type: 'object', properties: { requiredVersion: { $ref: '#/components/schemas/ProductVersion' } }
          } } } },
          '503': versionResponses['503']
        }
      }
    },
    '/api/v1/diagnostics/sessions': {
      post: {
        summary: 'Создать или обновить сессию',
        security: [{ writeToken: [] }],
        requestBody: { required: true, content: { 'application/json': { schema: { type: 'object', required: ['sessionId', 'productVersion'], properties: {
          sessionId: { $ref: '#/components/schemas/Id' },
          peerId: { $ref: '#/components/schemas/Id' },
          role: { type: 'string' },
          productVersion: { $ref: '#/components/schemas/ProductVersion' },
          lockHash: { type: 'string' }
        } } } } },
        responses: {
          '201': { description: 'Сессия сохранена' },
          '401': { description: 'Нет токена записи' },
          ...versionResponses
        }
      }
    },
    '/api/v1/diagnostics/batches': {
      post: {
        summary: 'Принять пакет ошибок',
        description: 'Повтор того же batchId не создаёт второй пакет. Тело можно сжать gzip, заголовок Content-Encoding: gzip. Лимит тела 256 КБ, после распаковки 1 МБ, не больше 200 событий.',
        security: [{ writeToken: [] }],
        parameters: [{ name: 'Content-Encoding', in: 'header', schema: { type: 'string', enum: ['gzip'] } }],
        requestBody: { required: true, content: { 'application/json': { schema: { type: 'object', required: ['batchId', 'sessionId', 'peerId', 'events', 'productVersion'], properties: {
          batchId: { $ref: '#/components/schemas/Id' },
          sessionId: { $ref: '#/components/schemas/Id' },
          peerId: { $ref: '#/components/schemas/Id' },
          productVersion: { $ref: '#/components/schemas/ProductVersion' },
          dropped: { type: 'integer' },
          events: { type: 'array', maxItems: 200, items: { type: 'object', required: ['eventId'], properties: {
            eventId: { $ref: '#/components/schemas/Id' },
            sequence: { type: 'integer' },
            level: { type: 'string' },
            source: { type: 'string' },
            message: { type: 'string' },
            utc: { type: 'string' },
            role: { type: 'string' },
            phase: { type: 'string' },
            moon: { type: 'string' },
            seed: { type: 'integer' },
            repeats: { type: 'integer' },
            schemaVersion: { type: 'integer', enum: [1, 2] },
            eventType: { type: 'string', nullable: true },
            stack: { type: 'string', nullable: true },
            detail: { type: 'string', nullable: true, description: 'JSON-текст объекта detail. Обрезка уменьшает поля, а не режет готовую строку.' },
            objectKey: { type: 'string', nullable: true },
            scene: { type: 'string', nullable: true },
            frame: { type: 'integer', nullable: true },
            contextStatus: { type: 'string', nullable: true }
          } } }
        } } } } },
        responses: {
          '200': { description: 'Пакет сохранён или уже был принят', content: { 'application/json': { schema: { type: 'object', properties: { duplicate: { type: 'boolean' }, stored: { type: 'integer' } } } } } },
          '401': { description: 'Нет токена записи' },
          '413': { description: 'Слишком большое тело' },
          '429': { description: 'Больше 60 запросов в минуту с одного адреса' },
          ...versionResponses
        }
      }
    },
    '/api/v1/diagnostics/reports': {
      post: {
        summary: 'Принять дневной отчёт',
        security: [{ writeToken: [] }],
        requestBody: { required: true, content: { 'application/json': { schema: { type: 'object', required: ['reportId', 'runId', 'dayId', 'productVersion'], properties: {
          reportId: { $ref: '#/components/schemas/Id' },
          sessionId: { $ref: '#/components/schemas/Id' },
          runId: { $ref: '#/components/schemas/Id' },
          dayId: { $ref: '#/components/schemas/Id' },
          productVersion: { $ref: '#/components/schemas/ProductVersion' },
          report: { type: 'object' }
        } } } } },
        responses: {
          '200': { description: 'Отчёт сохранён или уже был принят', content: { 'application/json': { schema: { type: 'object', properties: { duplicate: { type: 'boolean' } } } } } },
          '401': { description: 'Нет токена записи' },
          ...versionResponses
        }
      }
    },
    '/api/v1/admin/sessions': {
      get: {
        summary: 'Последние сессии',
        security: [{ adminToken: [] }],
        responses: {
          '200': { description: 'До 50 последних сессий' },
          '401': { description: 'Нет токена чтения' }
        }
      }
    },
    '/api/v1/admin/sessions/archive.zip': {
      get: {
        summary: 'Скачать ZIP с логами последних игр',
        description: 'В архив входят сохранённые события, участники и дневные отчёты. Сессии главного меню пропускаются.',
        security: [{ adminToken: [] }],
        parameters: [{ name: 'count', in: 'query', schema: { type: 'integer', minimum: 1, maximum: 40, default: 5 } }],
        responses: {
          '200': {
            description: 'ZIP с доступными сессиями. Если игр меньше запрошенного числа, архив содержит только доступные.',
            headers: { 'Content-Disposition': { schema: { type: 'string' } } },
            content: { 'application/zip': { schema: { type: 'string', format: 'binary' } } }
          },
          '400': { description: 'Количество игр должно быть целым числом от 1 до 40' },
          '401': { description: 'Нужен токен администратора' },
          '409': { description: 'Сервер уже формирует архив. Повторите после завершения загрузки.' }
        }
      }
    },
    '/api/v1/admin/sessions/{sessionId}': {
      get: {
        summary: 'Сессия, её ошибки и отчёты',
        security: [{ adminToken: [] }],
        parameters: [{ name: 'sessionId', in: 'path', required: true, schema: { $ref: '#/components/schemas/Id' } }],
        responses: {
          '200': { description: 'Сессия, до 200 последних ошибок и до 50 отчётов' },
          '401': { description: 'Нет токена чтения' },
          '404': { description: 'Сессия не найдена' }
        }
      }
    }
  }
}

export const docsPage = `<!DOCTYPE html>
<html lang="ru">
<head>
  <meta charset="utf-8">
  <title>CEGA Company API</title>
  <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.18.2/swagger-ui.css">
</head>
<body>
  <div id="swagger"></div>
  <script src="https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.18.2/swagger-ui-bundle.js"></script>
  <script>SwaggerUIBundle({ url: "/api/v1/openapi.json", dom_id: "#swagger" })</script>
</body>
</html>`
