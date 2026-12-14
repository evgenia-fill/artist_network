# artist_network
![alt](bd-schemas.png)

## Локальный запуск

### Демо-прототип

Установите Node.js 24 и выполните из корня репозитория.

```text
cd web
npm ci
npm run dev:mock
```

Откройте [демо PixelFlow](http://127.0.0.1:5173). Редактор открывается сразу
под демонстрационным профилем. В комплекте есть работы, лента и примеры
профилей. Демо-данные сбрасываются при перезапуске Vite. Для проверки
собранного демо используйте `npm run preview:mock` и откройте
[предпросмотр](http://127.0.0.1:4173).

### Полная версия с API

Запустите Docker Desktop или Docker Engine с Compose и выполните из корня:

```text
docker compose --profile app up -d --build --wait
```

Откройте [PixelFlow](http://127.0.0.1), зарегистрируйтесь и загрузите
изображение. Compose запускает PostgreSQL, RabbitMQ, API, Worker и веб-интерфейс.
Список собственных изображений загружается из аккаунта. В ленте можно
показывать все доступные работы, только свои или только работы друзей. Через профиль пользователя можно добавить его
в друзья, открыть галерею и поставить или убрать лайк.

Переключатель «Скрыть от друзей» оставляет проект доступным только вам.
Если файл приватный с самого начала, отметьте «Загрузить только для себя»
перед выбором изображения.

Редактор загружает JPEG, PNG и WebP размером от 1 байта до 10 МиБ
(10 485 760 байт). Редактор автоматически сохраняет правки через три секунды
после последнего изменения. Кнопка «Сохранить версию» сохраняет их сразу.
Откройте предыдущую версию через историю или нажмите «Сбросить», чтобы
вернуться к оригиналу.

Для разработки с автоматическим обновлением фронтенда выполните в `web`
`npm ci` и `npm run dev:api`. Vite проксирует `/api`, `/health` и `/hubs`
на `http://localhost:5193`. Если меняете `API_PORT` для Compose, укажите
соответствующий адрес в `PIXELFLOW_API_TARGET` в окружении или в `web/.env.local`.
Внешний порт PostgreSQL по умолчанию — `15432` (`PIXELFLOW_POSTGRES_PORT`).

Если запускаете API и Worker из разных каталогов, задайте им одинаковый
абсолютный путь к хранилищу изображений через `Storage__Path`.

## Метрики и логи

```text
docker compose --profile app --profile observability up -d --build --wait
```

### Метрики Prometheus

Откройте [Prometheus → Targets](http://127.0.0.1:9090/targets). Через
15–30 секунд должны появиться четыре источника со статусом **UP**.
Prometheus собирает метрики API, Worker, RabbitMQ и Loki. Сырые метрики API
доступны на [локальном /metrics](http://127.0.0.1:5193/metrics).

В [интерфейсе запросов](http://127.0.0.1:9090/query) попробуйте следующие выражения.

| Что посмотреть | PromQL |
| --- | --- |
| Доступность источников | `up` |
| Скорость HTTP-запросов к API | `sum(rate(http_requests_received_total{job="pixelflow-api"}[5m]))` |
| Принятые задачи обработки | `pixelflow_jobs_created_total{job="pixelflow-api"}` |
| 95-й перцентиль времени обработки задач, с | `histogram_quantile(0.95, sum by (le) (rate(pixelflow_job_processing_duration_seconds_bucket{job="pixelflow-worker"}[5m])))` |
| Задачи в БД по статусам | `pixelflow_jobs_by_status{job="pixelflow-worker"}` |
| Сообщения в очередях RabbitMQ | `rabbitmq_queue_messages{job="pixelflow-rabbitmq"}` |

Чтобы увидеть активность Worker, загрузите изображение и отправьте задачу через
`POST /api/images/{id}/jobs`.

### Логи Loki

Grafana Alloy читает stdout и stderr контейнеров API, Worker, Caddy,
PostgreSQL и RabbitMQ текущего Compose-проекта через сокет Docker.
Он отправляет записи в Loki с меткой `compose_service` (`api`, `worker`,
`web`, `postgres` или `rabbitmq`). Loki хранит логи семь дней в томе
`lokidata`. Том `alloydata` хранит позиции чтения между перезапусками.
Docker хранит и ротирует логи контейнеров через драйвер `local`.

Выполните запрос к API, чтобы получить `X-Correlation-Id` в заголовках ответа.
В примере ожидается HTTP 401, поскольку запрос выполнен без авторизации.

```sh
curl -i http://127.0.0.1/api/profile/me
```

Проверьте готовность Loki и подставьте полученный идентификатор в запрос.
В Windows используйте `curl.exe`.

```sh
curl http://127.0.0.1:3100/ready
curl -G http://127.0.0.1:3100/loki/api/v1/query_range --data-urlencode 'query={compose_service="api"} | json | correlationId="ВАШ_ID"' --data-urlencode 'since=15m' --data-urlencode 'limit=20'
```

Последние логи API и Worker также можно посмотреть напрямую.

```sh
docker compose --profile app logs --tail=100 -f api worker
```

### Сбор на сервере

```sh
docker compose -f docker-compose.deploy.yml --profile observability up -d --wait
```

Для автоматического запуска профиля при деплое задайте
`COMPOSE_PROFILES=observability` в серверном `.env`. Prometheus и Loki
доступны на loopback сервера. Для доступа со своего компьютера добавьте
к SSH-туннелю `-L 9090:127.0.0.1:9090 -L 3100:127.0.0.1:3100`.

## GitHub Actions

Workflow [PixelFlow CI/CD](.github/workflows/ci-cd.yml) запускается для PR
в `main` и при обновлении `main`. Он запускает тесты .NET, собирает обе
версии фронтенда и проверяет контейнеры, API, очередь задач, метрики и доставку логов в Loki.
После успешных проверок на `main` публикует образы
`ghcr.io/<владелец>/<репозиторий>-api`, `-worker` и `-web` с полным SHA
коммита как тегом. Публикация использует встроенный `GITHUB_TOKEN`.

```sh
docker compose -f docker-compose.deploy.yml up -d --build --wait
docker compose -f docker-compose.deploy.yml ps
curl -fsS http://127.0.0.1/health
```

API применяет миграции PostgreSQL при старте. Worker и Caddy запускаются после
проверки API. Изображения хранятся в общем томе API и Worker. PostgreSQL и
RabbitMQ используют свои постоянные тома.

Сайт по умолчанию использует порт 80. Если в существующем `.env` задан другой
порт, укажите `PIXELFLOW_WEB_PORT=80` для сервера или
`PIXELFLOW_LOCAL_WEB_PORT=80` для локального запуска.

На своём компьютере откройте SSH-туннель, подставив пользователя и публичный IP ВМ.
Для этого в группе безопасности Yandex Cloud достаточно открыть TCP 22 со своего IP.

```sh
ssh -N -L 8080:127.0.0.1:80 USER@VM_IP
```

Оставьте терминал с туннелем открытым и перейдите на <http://localhost:8080>.
Зарегистрируйтесь, загрузите изображение и проверьте сохранение правки.
Если запуск завершился ошибкой, посмотрите логи:

```sh
docker compose -f docker-compose.deploy.yml logs --tail=100 api worker web
```

Для доступа прямо по IP внутри доверенной сети задайте
`PIXELFLOW_WEB_BIND=0.0.0.0` в `.env`, разрешите TCP 80 только с нужных IP
в группе безопасности и повторите команду `up`. Адрес будет `http://VM_IP`.
Для входа через интернет используйте SSH-туннель, чтобы шифровать трафик.

### Настройки изображения

Для изменения яркости, контраста и размытия доступны отдельные авторизованные ручки:

- `POST /api/images/{id}/brightness` — яркость, `value` от `0` до `2` (значение `1` не меняет изображение).
- `POST /api/images/{id}/contrast` — контраст, `value` от `0` до `2` (значение `1` не меняет изображение).
- `POST /api/images/{id}/blur` — Gaussian blur, `value` от `0` до `20` (значение `0` не применяет размытие).

Тело каждого запроса: `{"value": 1.2}`. Каждый вызов создаёт новую версию изображения, сохраняет параметры операции и отправляет уведомление через существующий механизм обновлений изображений. Настройки также доступны в шагах шаблонов и фоновых задач: `{"type":"brightness","value":1.2}` (аналогично `contrast` и `blur`).
