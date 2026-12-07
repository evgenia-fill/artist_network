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

Откройте [PixelFlow](http://127.0.0.1:8180), зарегистрируйтесь и загрузите
изображение. Compose запускает PostgreSQL, RabbitMQ, API, Worker и веб-интерфейс.
Список собственных изображений загружается из аккаунта. В ленте можно
показывать все доступные работы, только свои или только работы друзей. Через профиль пользователя можно добавить его
в друзья, открыть галерею и поставить или убрать лайк.

Редактор загружает JPEG, PNG и WebP размером от 1 байта до 10 МиБ
(10 485 760 байт). Поворот, отражение, яркость, контраст и размытие можно
сохранить как версию сразу или отправить в очередь кнопкой «Сохранить в фоне».
Откройте предыдущую версию через историю или нажмите «Сбросить», чтобы
вернуться к оригиналу.

Для разработки с автоматическим обновлением фронтенда выполните в `web`
`npm ci` и `npm run dev:api`. Vite проксирует `/api`, `/health` и `/hubs`
на `http://localhost:5193`. Если меняете `API_PORT` для Compose, укажите
соответствующий адрес в `PIXELFLOW_API_TARGET` в окружении или в `web/.env.local`.
Внешний порт PostgreSQL по умолчанию — `15432` (`PIXELFLOW_POSTGRES_PORT`).

Если запускаете API и Worker из разных каталогов, задайте им одинаковый
абсолютный путь к хранилищу изображений через `Storage__Path`.

## Метрики Prometheus

```text
docker compose --profile app --profile observability up -d --build --wait
```

Откройте [Prometheus → Targets](http://127.0.0.1:9090/targets). Через
15–30 секунд должны появиться три источника со статусом **UP**:
`pixelflow-api`, `pixelflow-worker` и `pixelflow-rabbitmq`. Сырые метрики API
доступны на [локальном /metrics](http://127.0.0.1:5193/metrics).

В [интерфейсе запросов](http://127.0.0.1:9090/query) попробуйте следующие выражения.

| Что посмотреть | PromQL |
| --- | --- |
| Доступность источников | `up` |
| Скорость HTTP-запросов к API | `sum(rate(http_requests_received_total{job="pixelflow-api"}[5m]))` |
| Принятые задачи обработки | `pixelflow_jobs_created_total{job="pixelflow-api"}` |
| Задачи в БД по статусам | `pixelflow_jobs_by_status{job="pixelflow-worker"}` |
| Сообщения в очередях RabbitMQ | `rabbitmq_queue_messages{job="pixelflow-rabbitmq"}` |

Чтобы увидеть активность Worker, загрузите изображение и сохраните правку
в фоне. Для серверного Compose добавьте `--profile observability` к команде
запуска или задайте `COMPOSE_PROFILES=observability` в серверном `.env`.
Для просмотра удалённого Prometheus добавьте к SSH-туннелю
`-L 9090:127.0.0.1:9090`.

## GitHub Actions

Workflow [PixelFlow CI/CD](.github/workflows/ci-cd.yml) запускается для PR
в `main` и при обновлении `main`. Он запускает тесты .NET, собирает обе
версии фронтенда и проверяет контейнеры, API, очередь задач и метрики.
После успешных проверок на `main` публикует образы
`ghcr.io/<владелец>/<репозиторий>-api`, `-worker` и `-web` с полным SHA
коммита как тегом. Публикация использует встроенный `GITHUB_TOKEN`.

Для автоматического деплоя подготовьте Linux-сервер с Docker Compose и
`~/pixelflow/.env` по примеру ниже. Для приватных образов авторизуйте
пользователя деплоя в `ghcr.io` токеном с доступом на чтение пакетов.
Создайте GitHub Environment `production` и добавьте в него секреты:

| Секрет | Значение |
| --- | --- |
| `PIXELFLOW_DEPLOY_HOST` | DNS-имя или IP сервера, SSH на порту 22 |
| `PIXELFLOW_DEPLOY_USER` | Пользователь с доступом к Docker |
| `PIXELFLOW_DEPLOY_KEY` | Приватный SSH-ключ деплоя |
| `PIXELFLOW_DEPLOY_KNOWN_HOSTS` | Строка `known_hosts` с проверенным ключом сервера |

В переменных **репозитория** задайте `PIXELFLOW_DEPLOY_ENABLED=true`.
Следующий успешный запуск на `main` скопирует конфигурацию в `~/pixelflow`,
загрузит образы по SHA и проверит `/health` через веб-контейнер.

## Деплой на виртуальной машине без домена

На Linux ВМ установите Docker Engine с плагином Compose. Скопируйте проект на
сервер, включая `src/PixelFlow.Infrastructure/Storage/LocalFileStorage.cs`.
При первом запуске из корня проекта создайте `.env` с отдельными случайными
значениями для PostgreSQL, RabbitMQ и JWT:

```sh
(
  umask 077
  set -Ce
  postgres_password=$(openssl rand -hex 32)
  rabbitmq_password=$(openssl rand -hex 32)
  jwt_key=$(openssl rand -hex 32)
  printf 'POSTGRES_PASSWORD=%s\nRABBITMQ_PASSWORD=%s\nJWT_KEY=%s\n' \
    "$postgres_password" "$rabbitmq_password" "$jwt_key" > .env
)
```

При повторном запуске используйте тот же `.env`. Команды ниже предполагают, что
у вашей учётной записи есть доступ к Docker. При необходимости используйте `sudo`.

```sh
docker compose -f docker-compose.deploy.yml up -d --build --wait
docker compose -f docker-compose.deploy.yml ps
curl -fsS http://127.0.0.1:8080/health
```

API применяет миграции PostgreSQL при старте. Worker и Caddy запускаются после
проверки API. Изображения хранятся в общем томе API и Worker. PostgreSQL и
RabbitMQ используют свои постоянные тома.

На своём компьютере откройте SSH-туннель, подставив пользователя и публичный IP ВМ.
Для этого в группе безопасности Yandex Cloud достаточно открыть TCP 22 со своего IP.

```sh
ssh -N -L 8080:127.0.0.1:8080 USER@VM_IP
```

Оставьте терминал с туннелем открытым и перейдите на <http://localhost:8080>.
Зарегистрируйтесь, загрузите изображение и проверьте сохранение правки.
Если запуск завершился ошибкой, посмотрите логи:

```sh
docker compose -f docker-compose.deploy.yml logs --tail=100 api worker web
```

Для доступа прямо по IP внутри доверенной сети задайте
`PIXELFLOW_WEB_BIND=0.0.0.0` в `.env`, разрешите TCP 8080 только с нужных IP
в группе безопасности и повторите команду `up`. Адрес будет `http://VM_IP:8080`.
Для входа через интернет используйте SSH-туннель, чтобы шифровать трафик.

### Настройки изображения

Для изменения яркости, контраста и размытия доступны отдельные авторизованные ручки:

- `POST /api/images/{id}/brightness` — яркость, `value` от `0` до `2` (значение `1` не меняет изображение).
- `POST /api/images/{id}/contrast` — контраст, `value` от `0` до `2` (значение `1` не меняет изображение).
- `POST /api/images/{id}/blur` — Gaussian blur, `value` от `0` до `20` (значение `0` не применяет размытие).

Тело каждого запроса: `{"value": 1.2}`. Каждый вызов создаёт новую версию изображения, сохраняет параметры операции и отправляет уведомление через существующий механизм обновлений изображений. Настройки также доступны в шагах шаблонов и фоновых задач: `{"type":"brightness","value":1.2}` (аналогично `contrast` и `blur`).
