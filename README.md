# TimeManager API (v1)

REST API для тайм-менеджмента на **C# / .NET 10 (LTS)**, **Entity Framework Core**, **PostgreSQL** и **Swagger / OpenAPI**.

Подробная спецификация: [SPEC.md](./SPEC.md) · План реализации: [PLAN.md](./PLAN.md) · Ход работы: [PROGRESS.md](./PROGRESS.md)

## Структура solution
Один `TimeManager.sln` с чётко разделёнными проектами:
- `src/TimeManager.Domain` — сущности, перечисления, доменные правила и исключения.
- `src/TimeManager.Data` — `AppDbContext`, конфигурации EF Core, глобальные фильтры soft delete и миграции PostgreSQL.
- `src/TimeManager.Services` — бизнес-сервисы (Auth, Profile, Categories, Tasks, Subtasks, RecurrenceExpander, ConflictDetector, Calendar), Argon2id, JWT/SHA-256 и dev `LoggingEmailSender`.
- `src/TimeManager.Api` — контроллеры, Swagger/OpenAPI с Bearer `Authorize`, Rate Limiting и `ProblemDetails`.
- `tests/TimeManager.UnitTests` — xUnit модульные тесты.
- `tests/TimeManager.IntegrationTests` — интеграционные тесты на `WebApplicationFactory`.

## Быстрый старт через Docker Compose
```powershell
docker compose up --build
```
- API: `http://localhost:8080`
- Swagger UI: `http://localhost:8080/swagger`
- PostgreSQL: `localhost:5432` (db/user: `timemanager`)

## Локальный запуск (`dotnet run`)
1. Поднимите PostgreSQL (например, только базу из compose):
   ```powershell
   docker compose up -d postgres
   ```
2. Убедитесь, что в `src/TimeManager.Api/appsettings.Development.json` заданы строка подключения и `Jwt:SigningKey` (минимум 32 байта).
3. Запустите API (в `Development` миграции применяются автоматически при старте):
   ```powershell
   dotnet run --project src/TimeManager.Api
   ```
4. Откройте Swagger UI по адресу `/swagger` и нажмите **Authorize**, указав полученный JWT Access Token.

## Миграции EF Core
```powershell
# Добавить новую миграцию
dotnet ef migrations add <MigrationName> --project src/TimeManager.Data --startup-project src/TimeManager.Api

# Применить миграции вручную
dotnet ef database update --project src/TimeManager.Data --startup-project src/TimeManager.Api
```

## Запуск тестов
```powershell
dotnet build TimeManager.sln
dotnet test TimeManager.sln
```

> В `v1` письма подтверждения email и сброса пароля отправляются через `IEmailSender` с dev-реализацией `LoggingEmailSender`, которая пишет ссылку и токен в лог сервера. Для production замените реализацию `IEmailSender` на SMTP/провайдер писем и задайте надёжный `Jwt__SigningKey` через переменные окружения.
