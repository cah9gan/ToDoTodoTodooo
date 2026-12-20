# PROGRESS.md — Журнал разработки TimeManager API (v1)

Последнее обновление: 2026-12-20

## Текущий статус
- **Текущий этап:** Все 7 этапов плана завершены (v1 готов к запуску с PostgreSQL)
- **Состояние сборки:** ✅ `0 ошибок` (остаётся транзитивное предупреждение NuGet `NU1903` на `Microsoft.Bcl.Cryptography` 10.0.12 — см. заметки ниже)
- **Состояние тестов:** ✅ `23 / 23 пройдено` (`17` модульных + `6` интеграционных)
- **Smoke-тест Kestrel:** ✅ `/health` (`ok`), `/swagger/v1/swagger.json` (`200`), `/swagger/index.html` (`200`)
- **Docker (PostgreSQL + API):** ✅ `timemanager-postgres` (`healthy`, порт `5432`) и `timemanager-api` (порт `8080`) запущены, миграция `InitialCreate` применилась автоматически (все 8 таблиц + `__EFMigrationsHistory` созданы)

## Ход выполнения по этапам

### Этап 1. Каркас solution и инфраструктура
- [x] Созданы `.gitignore`, `.editorconfig`, `TimeManager.sln` и 6 проектов (`Domain`, `Data`, `Services`, `Api`, `UnitTests`, `IntegrationTests`)
- [x] Подключены NuGet-пакеты под .NET 10 (`EF Core 10.0.12`, `Npgsql 10.0.1`, `Konscious.Security.Cryptography.Argon2`, `JwtBearer 10.0.12`, `Swashbuckle.AspNetCore 10.1.0`, `Microsoft.OpenApi 2.12.0`, `xUnit`, `Mvc.Testing`, `EF Core Sqlite`)
- [x] Созданы `docker-compose.yml` (PostgreSQL 17 + API) и `Dockerfile`
- [x] Решение успешно собирается (`dotnet build`)

### Этап 2. Доменная модель (`TimeManager.Domain`)
- [x] Перечисления: `TaskItemStatus` (+ `IsTerminal()`), `TaskPriority`, `RecurrenceFrequency`, `OneTimeTokenPurpose`
- [x] Сущности: `User`, `RefreshToken`, `OneTimeToken`, `Category`, `TaskItem`, `SubtaskItem`, `RecurrenceRule`, `TaskOccurrenceOverride`
- [x] Доменные исключения (`AppException` и подклассы 400/401/403/404/409) и `DomainRules` (email, `#RRGGBB`, IANA часовые пояса, DST-безопасная конвертация, маски дней недели)

### Этап 3. Слой данных и миграции (`TimeManager.Data`)
- [x] Реализован `AppDbContext` и Fluent-конфигурации для всех 8 таблиц
- [x] Уникальные индексы (`users.Email`, `categories.(UserId, Name)`, `refresh_tokens.TokenHash`, `one_time_tokens.TokenHash`, `task_occurrence_overrides.(TaskItemId, OccurrenceDate)`)
- [x] Глобальные query-фильтры Soft Delete на `TaskItem`, `SubtaskItem`, `RecurrenceRule`, `TaskOccurrenceOverride`
- [x] Добавлен `AppDbContextFactory` и сгенерирована PostgreSQL-миграция `20261220213223_InitialCreate`
- [x] Добавлена SQLite-конвертация `DateTimeOffset` в UTC ticks (активируется **только** при провайдере SQLite для автономных интеграционных тестов; в PostgreSQL используется нативный `timestamptz`)

### Этап 4. Сервисы безопасности и авторизации (`TimeManager.Services`)
- [x] `Argon2idPasswordHasher` (уникальная соль, постоянное время сравнения `FixedTimeEquals`)
- [x] `TokenService` (JWT Access Token 15 мин, криптостойкие opaque-токены, SHA-256 хеширование)
- [x] `IEmailSender` + dev-реализация `LoggingEmailSender`
- [x] `AuthService` (register, login, refresh с ротацией и защитой от повторного использования, logout, logout-all, verify-email, resend-verification, forgot-password, reset-password)
- [x] `ProfileService` (get/update профиля и IANA-часового пояса, смена пароля с отзывом сессий, жёсткое удаление аккаунта)

### Этап 5. Бизнес-сервисы задач, повторений и календаря (`TimeManager.Services`)
- [x] `CategoryService` (CRUD с регистронезависимой Unicode-проверкой уникальности)
- [x] `TaskService` (CRUD, фильтры, поиск, пагинация, валидация all-day/timed/цветов/повторений, статус конкретной `occurrenceDate`, soft delete, корзина, restore)
- [x] `SubtaskService` (create, update, toggle, delete)
- [x] `RecurrenceExpander` (`Daily`, `Weekdays`, `Weekly`, `Monthly` с зажимом конца месяца, `Yearly` с високосными датами, `Interval`, `EndDate`, `MaxOccurrences`, сохранение локального времени при DST)
- [x] `ConflictDetector` (пересечения активных задач со временем; игнорирует all-day, `Completed`, `Cancelled` и смежные интервалы)
- [x] `CalendarService` (`GetTodayAsync` с виртуальным автопереносом просроченных и без дублирования пропущенных повторений; `GetRangeAsync` за произвольный период)

### Этап 6. API-слой, Swagger и документация (`TimeManager.Api`)
- [x] `Program.cs`: DI, Npgsql, строковые enum в JSON, JWT Bearer с привязкой к `IOptions<JwtOptions>` и `TimeProvider`, Rate Limiting на auth-эндпоинтах, `GlobalExceptionHandler` (`ProblemDetails`), Swagger/OpenAPI с Bearer `Authorize` и XML-комментариями, автоприменение миграций по флагу `Database:ApplyMigrationsOnStartup`
- [x] Контроллеры: `AuthController`, `ProfileController`, `CategoriesController`, `TasksController`, `SubtasksController`, `TodayController`, `CalendarController`
- [x] Документация и примеры: `TimeManager.http` и `README.md`

### Этап 7. Тестирование и приёмка
- [x] `TimeManager.UnitTests`: **17 / 17 пройдено** (повторения, DST, конфликты, Argon2id, JWT, SHA-256, цвета, часовые пояса)
- [x] `TimeManager.IntegrationTests`: **6 / 6 пройдено** (полный e2e-сценарий, проверка хешей в БД, ротация refresh и отзыв при повторном использовании, изоляция двух пользователей, часовой пояс UTC vs `Asia/Tokyo`, негативные кейсы `ProblemDetails`, контракт Swagger JSON, Rate Limiting `429`)
- [x] Живой smoke-прогон Kestrel: `HEALTH=ok`, `SWAGGER_JSON=200`, `SWAGGER_UI=200`

## Найденные и исправленные ошибки во время тестирования
1. **Конфликт версий пакетов при установке `Swashbuckle.AspNetCore 11.0.1`:** удалён лишний `Microsoft.AspNetCore.OpenApi`, зафиксирован `Swashbuckle.AspNetCore 10.1.0` + `Microsoft.OpenApi 2.12.0` и `Microsoft.EntityFrameworkCore.Relational 10.0.12`.
2. **Рассинхрон JWT-конфигурации и часов в `WebApplicationFactory`:** `JwtBearerOptions` и `RateLimiting` переведены на ленивое чтение `IOptions<JwtOptions>`, `IConfiguration` и `TimeProvider` (включая `LifetimeValidator`).
3. **Регистронезависимая проверка дублей категорий с кириллицей:** `LOWER()` в SQLite не опускает регистр кириллицы, поэтому проверка уникальности имени категории переведена на `StringComparison.OrdinalIgnoreCase` в `CategoryService` (одинаково корректно для любого языка и на PostgreSQL, и на SQLite).

## Ограничения среды и открытые замечания
- Добавлен `.dockerignore` (исключены `bin/`/`obj/`/`tests/`), чтобы локальные артефакты Windows не попадали в Linux-образ при `docker compose up --build`.
- Автоматические интеграционные тесты в `TimeManager.IntegrationTests` используют изолированный SQLite in-memory; сама PostgreSQL 17 в Docker поднята и проверена (миграция `InitialCreate`, `/health`, Swagger JSON и UI работают).
- При сборке выводится внешнее транзитивное предупреждение `NU1903` для пакета `Microsoft.Bcl.Cryptography 10.0.12` (тянется транзитивно из криптографических зависимостей .NET/JWT). Прямого использования уязвимого API в проекте нет; стоит обновить пакет при выходе патча от Microsoft.
