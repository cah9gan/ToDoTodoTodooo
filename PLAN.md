# PLAN.md — План реализации API тайм-менеджмента (v1)

План опирается на согласованную спецификацию в [SPEC.md](./SPEC.md). Журнал выполнения: [PROGRESS.md](./PROGRESS.md).

## Этап 1. Каркас solution и инфраструктура
- [x] Создать `.gitignore` и `.editorconfig` для .NET 10.
- [x] Создать solution `backend/TimeManager.sln` и 6 проектов:
  - `backend/src/TimeManager.Domain` (class library)
  - `backend/src/TimeManager.Data` (class library, ссылки на `Domain`)
  - `backend/src/TimeManager.Services` (class library, ссылки на `Domain`, `Data`)
  - `backend/src/TimeManager.Api` (ASP.NET Core Web API, ссылки на `Services`, `Data`, `Domain`)
  - `backend/tests/TimeManager.UnitTests` (xUnit)
  - `backend/tests/TimeManager.IntegrationTests` (xUnit + `Microsoft.AspNetCore.Mvc.Testing`)
- [x] Подключить необходимые NuGet-пакеты (EF Core, Npgsql, JwtBearer, Swashbuckle/OpenAPI, Argon2id библиотека `Konscious.Security.Cryptography.Argon2`, SQLite для тестов).
- [x] Создать `docker-compose.yml` (PostgreSQL + опциональный сервис API) и `Dockerfile`.
- [x] Проверить `dotnet build`.

## Этап 2. Доменная модель (`TimeManager.Domain`)
- [x] Определить перечисления: `TaskItemStatus`, `TaskPriority`, `RecurrenceFrequency`, `OneTimeTokenPurpose`.
- [x] Создать сущности: `User`, `RefreshToken`, `OneTimeToken`, `Category`, `TaskItem`, `SubtaskItem`, `RecurrenceRule`, `TaskOccurrenceOverride`.
- [x] Добавить вспомогательные доменные правила и исключения.
- [x] Проверить `dotnet build`.

## Этап 3. Слой данных и миграции (`TimeManager.Data`)
- [x] Реализовать `AppDbContext` и отдельные `IEntityTypeConfiguration<T>` для каждой сущности.
- [x] Настроить уникальные индексы, глобальный фильтр Soft Delete, каскадное удаление аккаунта и индексы выборок.
- [x] Сгенерировать начальную EF Core миграцию `InitialCreate` для PostgreSQL.
- [x] Проверить `dotnet build`.

## Этап 4. Сервисы безопасности и авторизации (`TimeManager.Services`)
- [x] Реализовать `IPasswordHasher` на **Argon2id**.
- [x] Реализовать `ITokenService` (JWT, refresh/one-time токены, SHA-256).
- [x] Реализовать `IEmailSender` и dev-реализацию `LoggingEmailSender`.
- [x] Реализовать `IAuthService` (`register`, `login`, `refresh`, `logout`, `logout-all`, `verify-email`, `resend-verification`, `forgot-password`, `reset-password`).
- [x] Реализовать `IProfileService`.

## Этап 5. Бизнес-сервисы задач, повторений и календаря (`TimeManager.Services`)
- [x] Реализовать `ICategoryService`.
- [x] Реализовать `ITaskService` (фильтры, поиск, пагинация, статус конкретной `occurrenceDate`, Soft Delete, корзина, восстановление).
- [x] Реализовать `ISubtaskService`.
- [x] Реализовать `RecurrenceExpander`.
- [x] Реализовать `ConflictDetector`.
- [x] Реализовать `ICalendarService` (`GetTodayAsync`, `GetRangeAsync`).

## Этап 6. API-слой, Swagger и документация (`TimeManager.Api`)
- [x] Настроить `Program.cs` (DI, Npgsql, JWT Bearer, Rate Limiting, `ProblemDetails`, Swagger с Bearer `Authorize`, автоприменение миграций по флагу).
- [x] Реализовать контроллеры (`Auth`, `Profile`, `Categories`, `Tasks`, `Subtasks`, `Today`, `Calendar`).
- [x] Создать `TimeManager.http` и `README.md`.

## Этап 7. Тестирование и приёмка
- [x] **Unit-тесты (`TimeManager.UnitTests`)** — 17/17 пройдено.
- [x] **Интеграционные тесты (`TimeManager.IntegrationTests`)** — 6/6 пройдено (включая негативные сценарии и изоляцию пользователей).
- [x] **Проверка Swagger и smoke-прогон** — `HEALTH=ok`, `SWAGGER_JSON=200`, `SWAGGER_UI=200`.
- [x] Проверить `dotnet build` и `dotnet test`.
