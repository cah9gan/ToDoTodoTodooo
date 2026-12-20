# TimeManager (v1)

Полноценное приложение для тайм-менеджмента: **REST API** на `.NET 10 / EF Core / PostgreSQL / Swagger` + современный **веб-интерфейс** на `React / TypeScript / Vite / Tailwind CSS` (светлая и тёмная темы, языки **RU / EN / FR**).

Спецификация API: [SPEC.md](./SPEC.md) · План: [PLAN.md](./PLAN.md) · Журнал разработки: [PROGRESS.md](./PROGRESS.md)

## Структура репозитория
```text
testProj/
├── backend/                  # C# / .NET 10 solution
│   ├── TimeManager.sln
│   ├── Dockerfile
│   ├── TimeManager.http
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
└── docker-compose.yml        # PostgreSQL 17 + API + Frontend (Nginx)
```

## Быстрый старт через Docker Compose
```powershell
docker compose up --build -d
```
После запуска:
- **Frontend (UI):** http://localhost:3000
- **Backend API:** http://localhost:8080
- **Swagger UI:** http://localhost:8080/swagger
- **PostgreSQL:** `localhost:5432` (db/user: `timemanager`)

## Локальная разработка

### Backend (`backend/`)
```powershell
# Поднять только PostgreSQL
docker compose up -d postgres

# Запустить API (в Development миграции применяются автоматически)
dotnet run --project backend/src/TimeManager.Api

# Тесты и сборка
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

> В `v1` письма подтверждения email и сброса пароля отправляются через `IEmailSender` с dev-реализацией `LoggingEmailSender`, которая пишет ссылку и токен в лог контейнера/консоли API.
