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

## Этап 7. Тестирование и приёмка (v1)
- [x] **Unit-тесты (`TimeManager.UnitTests`)** — 17/17 пройдено.
- [x] **Интеграционные тесты (`TimeManager.IntegrationTests`)** — 6/6 пройдено (включая негативные сценарии и изоляцию пользователей).
- [x] **Проверка Swagger и smoke-прогон** — `HEALTH=ok`, `SWAGGER_JSON=200`, `SWAGGER_UI=200`.
- [x] Проверить `dotnet build` и `dotnet test`.

---

# План реализации Backend v2

Опирается на раздел 11 в [SPEC.md](./SPEC.md). Реализуется поэтапно после согласования.

## Этап 8. Стабилизация, исправление багов и инфраструктура (техдолг)
- [x] Сузить SQL-запросы в `CalendarService.LoadActiveTasksForCalendarAsync` (не загружать в память неактуальные разовые/завершённые задачи для `today` и `[from, to]`).
- [x] Подключить `UseForwardedHeaders` в `Program.cs` (с доверием к локальным/docker-сетям прокси), чтобы Rate Limiting работал по реальному IP клиента за Nginx.
- [x] В `ProfileService.UpdateProfileAsync` пересчитывать `StartDate` у существующих задач со временем (`!IsAllDay && StartAtUtc != null`) при смене `TimeZoneId`.
- [x] В `TaskService.UpdateStatusAsync` валидировать, что `occurrenceDate` входит в расписание `RecurrenceRule` (или является перенесённой датой существующего override).
- [x] В `RecurrenceExpander` поддержать `Interval` для частоты `Weekdays` (покрыть unit-тестами).
- [x] Разделить health-эндпоинты: `/health` (обратная совместимость, liveness), `/health/live` и `/health/ready` (проверка подключения к PostgreSQL).
- [x] Заменить плейсхолдер `Security:FrontendBaseUrl` в конфиге и переменных окружения `docker-compose.yml`.
- [x] Добавить фоновый `TokenCleanupHostedService` для периодического удаления истёкших/отозванных `RefreshToken` и истёкших/использованных `OneTimeToken`.
- [x] Добавить **Mailpit** в `docker-compose.yml` для локальной проверки писем.

## Этап 9. Расширение модели данных и миграция v2 (`Domain` + `Data`)
- [x] Расширить `RefreshToken`: поля `UserAgent`, `IpAddress`, `LastUsedAtUtc`.
- [x] Расширить `User`: `PendingEmail`, `CalendarFeedTokenHash`, `CalendarFeedTokenCreatedAtUtc`.
- [x] Добавить `OneTimeTokenPurpose.EmailChange`.
- [x] Расширить `TaskOccurrenceOverride`: nullable `Status`, `IsSkipped`, `RescheduledStartDate`, `RescheduledStartAtUtc`, `RescheduledEndAtUtc` + конфигурация и индексы.
- [x] Добавить сущности: `SubtaskOccurrenceOverride`, `TaskReminder`, `PushSubscription`, `ReminderDeliveryLog`.
- [x] Добавить EF-конфигурации, уникальные индексы, каскадное удаление и сгенерировать миграцию PostgreSQL `BackendV2` *(часть по `TaskOccurrenceOverride` вынесена в миграцию `OccurrenceRescheduleAndSkip`)*.

## Этап 10. Задачи, корзина, подзадачи и повторения v2
- [x] Реализовать окончательное удаление (`DELETE /api/tasks/{id}/permanent`) и очистку корзины (`DELETE /api/tasks/trash`).
- [x] Расширить `GET /api/tasks`: фильтры `from`, `to`, `overdueOnly` и сортировка (`sortBy`, `sortDir`).
- [x] Реализовать массовые операции: `POST /api/tasks/bulk/status`, `POST /api/tasks/bulk/reschedule`, `POST /api/tasks/bulk/delete`.
- [x] Реализовать пропуск и перенос отдельного экземпляра повторяющейся задачи (`PUT /api/tasks/{id}/occurrences/{date}`, `DELETE /api/tasks/{id}/occurrences/{date}`) и учёт этих переопределений в `CalendarService` / `RecurrenceExpander` (с валидацией `OccursOnDate` и флагом `isRescheduled` + `originalDate`).
- [x] Реализовать `PUT /api/tasks/{taskId}/subtasks/reorder`.
- [x] Реализовать независимое переключение подзадач для конкретной даты повторяющейся задачи (`occurrenceDate` в `PATCH /api/tasks/{taskId}/subtasks/{subtaskId}/toggle` и `PUT`) с возвратом эффективных статусов в `/api/today` и `/api/calendar`.

## Этап 11. Безопасность, сессии, смена email и SMTP
- [x] Реализовать `MailKitEmailSender` (SMTP) и выбор провайдера `Email:Provider` (`Logging` / `Smtp`). Добавить шаблон письма для смены email и уведомления на старый адрес.
- [x] Реализовать смену email: `POST /api/profile/change-email` (проверка пароля, отправка токена на новый email) и `POST /api/auth/confirm-email-change` (перенос email + уведомление на старый адрес + сброс `PendingEmail`).
- [x] Реализовать список и отзыв сессий: `GET /api/auth/sessions`, `DELETE /api/auth/sessions/{id}`, сохранение `UserAgent` / `IpAddress` / `LastUsedAtUtc`.
- [x] Добавить 15-секундное grace window при ротации `refresh`-токена (через краткоживущий кэш в памяти без хранения raw-токенов в БД; после окна повторное использование отзывает все сессии).

## Этап 12. Напоминания и уведомления (Email + Web Push)
- [x] Реализовать CRUD напоминаний на задачу (множественные напоминания, сдвиг `OffsetMinutesBefore` для задач со временем и `LocalTimeOfDay` по умолчанию `09:00` для `all-day`, поддержка повторяющихся экземпляров).
- [x] Реализовать управление Web Push подписками (`/api/push-subscriptions`: регистрация, список, удаление, публичный VAPID-ключ).
- [x] Реализовать `IReminderDispatcher` с каналами **Email** (`IEmailSender`) и **Web Push** (`WebPush`).
- [x] Реализовать фоновый `ReminderHostedService` с расчётом локального времени пользователя (DST-safe), учётом `IsSkipped` / переносов / терминальных статусов и идемпотентностью через `ReminderDeliveryLog`.

## Этап 13. Статистика и экспорт (`.ics` + JSON)
- [x] Реализовать `GET /api/stats?from=...&to=...` (сводка: создано, выполнено, отменено, просрочено, `%` выполнения; разбивки по категориям и приоритетам; динамика по дням).
- [x] Реализовать `GET /api/export/json` (полный бэкап данных пользователя без секретов и токенов).
- [x] Реализовать генератор `.ics` (RFC 5545): `GET /api/export/ics` (авторизованная выгрузка) и webcal-подписка по секретному токену (`POST /api/calendar/feed-token`, `DELETE /api/calendar/feed-token`, `GET /api/calendar/feed/{token}.ics`).

## Этап 14. Тестирование, документация и приёмка v2
- [x] Обновить/дополнить unit-тесты (`OccursOnDate`, `Weekdays` interval, DST-расчёт напоминаний — **20/20**).
- [x] Дополнить интеграционные тесты новыми сценариями v2 (разовый перенос/пропуск, `TimeZoneId` пересчёт, `TokenCleanupService`, корзина/фильтры/bulk/подзадачи, сессии/grace window/смена email, напоминания/WebPush, `/api/stats`/JSON/`.ics`/`webcal` — **13/13**). Живой **PostgreSQL 17** проверен через Docker Compose + миграция `BackendV2` + smoke-прогон (включая реальную SMTP-доставку в **Mailpit**).
- [x] Обновить `TimeManager.http`, Swagger-описания, `README.md` (новые переменные SMTP/VAPID/Mailpit) и `PROGRESS.md`.
- [x] Прогнать `dotnet build`, `dotnet test` и smoke-проверку Docker Compose (API + PostgreSQL + Mailpit + Frontend).

---

# План реализации Frontend v2

Опирается на раздел 12 в [SPEC.md](./SPEC.md). Начинается после готовности соответствующих эндпоинтов Backend v2 (или параллельно по этапам).

## Этап 15. Дизайн-система, общие компоненты, навигация и ссылки из писем
- [x] Подключить `Recharts` (и настроить цвета/подсказки под CSS-переменные light/dark).
- [x] Реализовать единый `ConfirmDialog` и заменить все `window.confirm`.
- [x] Реализовать `Toast`-систему (успех/ошибка + кнопка **Undo** при мягком удалении и смене статуса).
- [x] Улучшить типографику, отступы, пустые состояния, скелетоны загрузки и единый вид карточек/модалов.
- [x] Обновить навигацию (`Layout`): добавить `/tasks` и `/stats`; на мобильном — 4 основных таба + меню **«Ещё»** (`Категории`, `Корзина`, `Профиль`).
- [x] Добавить маршруты/обработку `?token=...` из ссылок писем (подтверждение email, сброс пароля, подтверждение смены email).
- [x] Дополнить словари **RU / EN / FR** для всех новых элементов интерфейса.

## Этап 16. API-клиент, типы и интеграция повторений/подзадач/корзины
- [x] Обновить `types.ts` и `api/client.ts` под все новые эндпоинты Backend v2.
- [x] В `CalendarPage`: обновить недельный вид (`WeekTimelineView`) на **полный экран с 24-часовой временной шкалой**, полосой `all-day`, линией текущего времени, разнесением пересекающихся задач и drag-and-drop по дням/слотам (шаг 15 мин). Для повторяющихся задач drag-and-drop переносит **только один экземпляр** (`PUT /api/tasks/{id}/occurrences/{originalDate}`) без изменения всей серии; добавлены Toast с **Undo**, пропуск и сброс переопределения.
- [x] В `TodayPage` и `CalendarPage`: передавать `occurrenceDate` при переключении подзадач повторяющихся задач.
- [x] В `TaskModal`: добавить переупорядочивание подзадач (`reorder`), секцию напоминаний (`Email` / `WebPush`, множественные правила) и управление текущим экземпляром повторения.
- [x] В `TrashPage`: добавить «Удалить навсегда» и «Очистить корзину» через `ConfirmDialog`.

## Этап 17. Новые страницы `/tasks` и `/stats`
- [x] Реализовать страницу **«Все задачи» (`/tasks`)**: пагинация, поиск, фильтры (`status`, `priority`, `categoryId`, `from`, `to`, `overdueOnly`), сортировка (`sortBy`, `sortDir`) и панель **bulk-действий** (`status`, `reschedule`, `delete`).
- [x] Реализовать страницу **«Статистика» (`/stats`)**: выбор периода + пресеты, сводные карточки и графики **Recharts** (динамика по дням, категории, приоритеты) с поддержкой light/dark и RU/EN/FR.

## Этап 18. Расширение `ProfilePage`, PWA и Web Push
- [x] Добавить секцию **«Активные сессии»** (список устройств с `UserAgent`, `IpAddress`, `LastUsedAtUtc`, отметка текущей и отзыв).
- [x] Добавить секцию **«Смена email»** (пароль + новый email + отображение `PendingEmail`).
- [x] Добавить секцию **«Экспорт и подписка»**: скачивание JSON, скачивание `.ics`, выпуск/копирование/отзыв `webcal`-ссылки.
- [x] Добавить базовый `manifest.json` и Service Worker (`sw.js`) для приёма **Web Push** уведомлений (без сложного оффлайн-кэша), плюс управление подпиской в `ProfilePage`.

## Этап 19. Тестирование и приёмка Frontend v2
- [x] Подключить **React Testing Library** к Vitest и покрыть ключевые компоненты/модалы (`ConfirmDialog`, `ToastProvider` + Undo, `FilterBar`, `WeekTimelineView`, утилиты дат и i18n — **10/10**).
- [x] Настроить **Playwright** (`playwright.config.ts`, `test:e2e`) и написать E2E-тест основных потоков (`e2e/app.spec.ts`: `auth`, `today`, `calendar`, `tasks`, `stats`, `trash`, `profile`). *(Для запуска браузера в новой среде выполнить `npx playwright install chromium`.)*
- [x] Прогнать `npm test`, `npm run build`, обновить `PROGRESS.md` и проверить стек в Docker Compose (`UI=200`, `MANIFEST=200`, `SW=200`, `MAILPIT=200`, `HEALTH_READY=ready/ok`).

## Этап 20. UX-улучшения недельного календаря (в бэклоге)
- [ ] **Подсветка и выделение диапазона времени на таймлайне (`WeekTimelineView`):**
  - При наведении курсора на пустое место дня показывать подсвеченную область времени (с привязкой к сетке 15/30 мин) и подпись интервала (например, `14:30 – 15:00`).
  - Поддержать **drag-to-select** (зажать ЛКМ и протянуть вниз/вверх внутри колонки дня), чтобы выделить произвольный интервал времени с живой подсветкой границ `start – end`.
  - При отпускании кнопки мыши (или клике) открывать `TaskModal` с предзаполненными `date`, `defaultStartTime` и `defaultEndTime` (`isAllDay = false`).
  - Корректно не конфликтовать с drag-and-drop существующих задач и кликами по карточкам/кнопкам; отмена выделения по `Escape`.
  - Покрыть компонентным тестом в `Components.test.tsx` (подсветка при hover и выделение интервала).
