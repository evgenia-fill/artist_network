# artist_network
![alt](bd-schemas.png)

## Фронтенд

Запустите API и выполните в каталоге `web`:

```sh
npm ci
npm run dev
```

Vite проксирует `/api` на `http://localhost:5193`, а `/hubs` — на отдельный
SignalR-сервис `http://localhost:8081` (WebSocket). Для других адресов задайте
`PIXELFLOW_API_TARGET` и `PIXELFLOW_SIGNALR_TARGET` в окружении Vite или в
`web/.env.local`. При раздаче сборки настройте проксирование `/api` на API,
а `/hubs` — на SignalR-сервис на том же домене.

Редактор загружает JPEG, PNG и WebP размером от 1 байта до 10 МиБ
(10 485 760 байт). Поворот и отражение сохраняются как новая версия.
Чтобы открыть предыдущую версию, выберите её в истории. Кнопка «Сбросить»
возвращает оригинал. API предоставляет историю по идентификатору изображения,
поэтому список загруженных изображений привязан к браузеру.

Для демонстрации друзей, лайков и цветокоррекции используйте `npm run dev:mock`.

Фоновые задачи выполняет отдельный Worker. Realtime-обновления вынесены в отдельный
`PixelFlow.SignalR`: API публикует события в RabbitMQ, а SignalR-сервис доставляет
их подключённым клиентам. При локальном запуске API и Worker задайте им одинаковый
абсолютный путь к хранилищу изображений через `Storage__Path`.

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

API применяет миграции PostgreSQL при старте. Worker, SignalR и Caddy запускаются
как отдельные сервисы. Caddy направляет `/api/*` в API, а `/hubs/*` — в SignalR.
Изображения хранятся в общем томе API и Worker. PostgreSQL и RabbitMQ используют
свои постоянные тома.

На своём компьютере откройте SSH-туннель, подставив пользователя и публичный IP ВМ.
Для этого в группе безопасности Yandex Cloud достаточно открыть TCP 22 со своего IP.

```sh
ssh -N -L 8080:127.0.0.1:8080 USER@VM_IP
```

Оставьте терминал с туннелем открытым и перейдите на <http://localhost:8080>.
Зарегистрируйтесь, загрузите изображение и проверьте сохранение правки.
Если запуск завершился ошибкой, посмотрите логи:

```sh
docker compose -f docker-compose.deploy.yml logs --tail=100 api worker signalr web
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

Тело каждого запроса: `{"value": 1.2}`. Каждый вызов создаёт новую версию изображения, сохраняет параметры операции и публикует событие в RabbitMQ; отдельный SignalR-сервис доставляет обновление подключённым клиентам. Настройки также доступны в шагах шаблонов и фоновых задач: `{"type":"brightness","value":1.2}` (аналогично `contrast` и `blur`).
