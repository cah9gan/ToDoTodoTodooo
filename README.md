# TimeManager (v1 + Backend v2)

Полноценное приложение для тайм-менеджмента: **REST API** на `.NET 10 / EF Core / PostgreSQL / Swagger / MailKit / WebPush` + современный **веб-интерфейс** на `React / TypeScript / Vite / Tailwind CSS` (светлая и тёмная темы, языки **RU / EN / FR**, полноэкранный недельный таймлайн с разовым переносом повторяющихся задач).

Спецификация: [SPEC.md](./SPEC.md) · План: [PLAN.md](./PLAN.md) · Журнал разработки: [PROGRESS.md](./PROGRESS.md)

## Структура репозитория
```text
testProj/
├── backend/                  # C# / .NET 10 solution
│   ├── TimeManager.sln
│   ├── Dockerfile
│   ├── TimeManager.http      # Готовые запросы v1 + v2
│   ├── src/
│   │   ├── TimeManager.Domain
│   │   ├── TimeManager.Data
│   │   ├── TimeManager.Services
│   │   └── TimeManager.Api
│   └── tests/
│       ├── TimeManager.UnitTests
│       └── TimeManager.IntegrationTests
├── frontend/                 # React + TypeScript + Vite + Tailwind CSS
│   ├── Dockerfile
│   ├── nginx.conf
│   └── src/
└── docker-compose.yml        # PostgreSQL 17 + Mailpit + API + Frontend (Nginx)
```

## Быстрый старт через Docker Compose
```powershell
docker compose up --build -d
```
После запуска:
- **Frontend (UI):** http://localhost:3000
- **Backend API:** http://localhost:8080
- **Swagger UI:** http://localhost:8080/swagger
- **Health Checks:** `/health`, `/health/live`, `/health/ready`
- **Mailpit (локальные письма):** http://localhost:8025 (SMTP: `localhost:1025`)
- **PostgreSQL:** `localhost:5432` (db/user: `timemanager`)

## Основные возможности Backend v2
- Разовый перенос, пропуск и сброс экземпляра повторяющейся задачи (`PUT/DELETE /api/tasks/{id}/occurrences/{date}`) без изменения всей серии.
- Независимые статусы подзадач по датам (`occurrenceDate`) и `PUT /api/tasks/{taskId}/subtasks/reorder`.
- Окончательное удаление задачи (`DELETE /api/tasks/{id}/permanent`) и очистка корзины (`DELETE /api/tasks/trash`).
- Расширенные фильтры `GET /api/tasks` (`from`, `to`, `overdueOnly`, `sortBy`, `sortDir`) и массовые операции (`POST /api/tasks/bulk/status|reschedule|delete`).
- **MailKit SMTP** (`Email:Provider`: `Logging` / `Smtp`), смена email с подтверждением и уведомлением на старый адрес.
- Управление активными сессиями (`GET /api/auth/sessions`, `DELETE /api/auth/sessions/{id}`) и 15-секундное grace window при ротации `refresh`-токена.
- Напоминания (`Email` + `WebPush` VAPID) с фоновым планировщиком `ReminderHostedService` и идемпотентностью через `ReminderDeliveryLog`.
- Статистика `GET /api/stats`, полный JSON-бэкап `GET /api/export/json`, экспорт `.ics` (`GET /api/export/ics`) и `webcal`-подписка по секретному SHA-256-токену (`POST/DELETE /api/calendar/feed-token`, `GET /api/calendar/feed/{token}.ics`).

## Переменные окружения (дополнительно в v2)
- `Email__Provider`: `Logging` (по умолчанию в dev) или `Smtp` (в Docker Compose настроено на `mailpit:1025`).
- `Email__Smtp__Host`, `Email__Smtp__Port`, `Email__Smtp__Username`, `Email__Smtp__Password`, `Email__Smtp__FromAddress`, `Email__Smtp__UseSsl`, `Email__Smtp__UseStartTls`.
- `WebPush__PublicKey`, `WebPush__PrivateKey`, `WebPush__Subject` (ключи VAPID для браузерных уведомлений).
- `Security__FrontendBaseUrl` (по умолчанию `http://localhost:3000`).
- `Jwt__RefreshGraceWindowSeconds` (по умолчанию `15`).

## Локальная разработка

### Backend (`backend/`)
```powershell
docker compose up -d postgres mailpit
dotnet run --project backend/src/TimeManager.Api
dotnet build backend/TimeManager.sln
dotnet test backend/TimeManager.sln
```

#### Миграции EF Core
```powershell
dotnet ef migrations add <MigrationName> --project backend/src/TimeManager.Data --startup-project backend/src/TimeManager.Api
dotnet ef database update --project backend/src/TimeManager.Data --startup-project backend/src/TimeManager.Api
```

### Frontend (`frontend/`)
```powershell
cd frontend
npm install
npm run dev      # http://localhost:5173 (проксирует /api на http://localhost:8080)
npm test         # Vitest юнит-тесты
npm run build    # Production-сборка (tsc + vite build)
```
