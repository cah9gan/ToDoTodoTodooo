# PROGRESS.md — Журнал разработки TimeManager (v1)

Последнее обновление: 2026-12-20

## Текущий статус
- **Backend (`backend/`):** ✅ **v1 + v2 полностью реализованы (Этапы 8–14)**, **`33 / 33` тестов** (`20 / 20` unit, `13 / 13` integration).
- **Frontend (`frontend/`):** ✅ **v1 + v2 полностью реализованы (Этапы 15–20)**, **`11 / 11` Vitest + React Testing Library тестов**, чистый `npm run build`, настроен **Playwright** (`e2e/app.spec.ts`).
- **Docker Compose:** ✅ Все 4 контейнера запущены (`postgres` 17 `healthy`, `mailpit` `healthy` на `:8025`, `api` на `:8080`, `frontend` на `:3000`). Живая проверка: `UI=200`, `MANIFEST=200`, `SW=200`, `MAILPIT=200`, `HEALTH_READY=ready/ok`.

## Журнал обновлений v2 (планирование и реализация)
- [x] Проведено интервью по Backend v2 (3 раунда): зафиксированы требования по техдолгу, `TaskOccurrenceOverride` (`isSkipped`/перенос), `SubtaskOccurrenceOverride`, корзине, bulk-операциям, MailKit SMTP + Mailpit, смене email, сессиям с 15с grace window, напоминаниям (Email + Web Push), `/api/stats`, экспорту JSON/ `.ics` и webcal-подписке.
- [x] Проведено интервью по Frontend v2 (2 раунда): зафиксированы требования по интеграции с Backend v2, `/tasks` + bulk, `/stats` (Recharts), `ProfilePage` (сессии, смена email, Web Push + PWA manifest/SW, экспорт JSON/`.ics`/webcal), `ConfirmDialog`, `Toast` + Undo, авточтению `?token=...`, мобильному меню «Ещё», RU/EN/FR + light/dark, React Testing Library и Playwright E2E.
- [x] Обновлены `SPEC.md` (разделы 11–12), `PLAN.md` (Этапы 8–19) и `PROGRESS.md` с учётом полноэкранного недельного таймлайна и разового переноса повторяющихся задач без изменения серии.
- [x] **Backend (`OccurrenceRescheduleAndSkip`):** расширена сущность `TaskOccurrenceOverride` (`Status?`, `IsSkipped`, `RescheduledStartDate`, `RescheduledStartAtUtc`, `RescheduledEndAtUtc`), сгенерирована EF Core миграция PostgreSQL, добавлены `RecurrenceExpander.OccursOnDate`, `PUT/DELETE /api/tasks/{id}/occurrences/{date}`, флаг `IsRescheduled` + `OriginalDate` в ответах календаря и «Сегодня», прогнаны unit/integration тесты (`25 / 25`).
- [x] **Frontend (`WeekTimelineView`):** переделан недельный режим календаря на всю ширину/высоту экрана с 24-часовой временной шкалой, полосой «Весь день», линией текущего времени, автоскроллом, разнесением пересекающихся задач, кликом по пустому слоту (`defaultStartTime` в `TaskModal`), drag-and-drop по дням и времени (шаг 15 мин) — для повторяющихся задач переносится **только один экземпляр**, добавлены переводы **RU / EN / FR**, Toast с **Undo**, пропуск и сброс переопределения. Пройдены `npm test` (`6 / 6`) и `npm run build`.
- [x] Пересобрать/перезапустить Docker Compose: применена миграция `20261220224602_OccurrenceRescheduleAndSkip` на живом **PostgreSQL 17**, все 3 контейнера (`postgres` healthy, `api` `:8080`, `frontend` `:3000`) запущены, `UI_STATUS=200`, `PROXY_HEALTH=ok`, эндпоинт `/api/tasks/{id}/occurrences/{date}` подтверждён в Swagger.
- [x] Создан коммит `e97c457` (спеки/планы v2 + полноэкранный недельный таймлайн + разовый перенос повторяющихся задач).
- [x] **Этап 8 (стабилизация и инфраструктура v2):** SQL-фильтрация в `CalendarService`, `UseForwardedHeaders` в `Program.cs` (loopback + RFC1918 Docker-сети), пересчёт `StartDate` при смене `TimeZoneId`, поддержка `Interval` для `Weekdays`, `/health/live` и `/health/ready`, `ITokenCleanupService` + `TokenCleanupHostedService`, `Security:FrontendBaseUrl`, **Mailpit** (`:1025` SMTP / `:8025` Web UI) в `docker-compose.yml`. Тесты: **`28 / 28`** (`19` unit, `9` integration).
- [x] **Этап 9 (модель данных v2):** расширены `RefreshToken` и `User`, добавлен `OneTimeTokenPurpose.EmailChange`, созданы сущности и EF-конфигурации `SubtaskOccurrenceOverride`, `TaskReminder`, `PushSubscription`, `ReminderDeliveryLog`, сгенерирована миграция `BackendV2`.
- [x] **Этап 10 (задачи, корзина, подзадачи v2):** реализованы `DELETE /api/tasks/{id}/permanent`, `DELETE /api/tasks/trash`, фильтры `from`/`to`/`overdueOnly` и сортировка (с семантической сортировкой `priority` через SQL `CASE WHEN`), bulk-операции (`status`, `reschedule`, `delete`), `PUT /api/tasks/{taskId}/subtasks/reorder` и пер-датовые статусы подзадач для повторяющихся задач. Тесты: **`29 / 29`** (`19` unit, `10` integration).
- [x] **Этап 11 (SMTP, смена email, сессии и grace window):** подключён `MailKit 4.18.1` + `MailKitEmailSender` (переключение `Email:Provider`: `Logging` / `Smtp`, в `docker-compose.yml` настроена отправка в `mailpit`), реализованы `POST /api/profile/change-email`, `POST /api/auth/confirm-email-change`, `GET /api/auth/sessions` (метаданные `UserAgent`/`IpAddress`/`LastUsedAtUtc` + `isCurrent`), `DELETE /api/auth/sessions/{id}`, и 15-секундное grace window при ротации `refresh` (в `IMemoryCache`, без хранения raw-токенов в БД). Тесты: **`30 / 30`** (`19` unit, `11` integration).
- [x] **Этап 12 (напоминания Email + Web Push):** подключён `WebPush 1.0.13`, реализованы `ReminderService` (`GET/POST/PUT/DELETE /api/tasks/{taskId}/reminders`), `PushSubscriptionService` (`/api/push-subscriptions` + VAPID public key), `IWebPushSender` / `WebPushSender` (автоудаление истёкших 404/410 подписок), `ReminderDispatcher` (DST-safe, учёт `IsSkipped`/переносов/терминальных статусов, идемпотентность через `ReminderDeliveryLog`) и фоновый `ReminderHostedService`. Тесты: **`32 / 32`** (`20` unit, `12` integration).
- [x] **Этап 13 (статистика и экспорт):** реализованы `StatsService` (`GET /api/stats?from=...&to=...`), `ExportService` (`GET /api/export/json` без секретов/хешей, `GET /api/export/ics` по RFC 5545 с CRLF и экранированием, `POST/DELETE /api/calendar/feed-token` и `GET /api/calendar/feed/{token}.ics`). Тесты: **`33 / 33`** (`20` unit, `13` integration).
- [x] **Этап 14 (приёмка Backend v2):** обновлены `backend/TimeManager.http`, `README.md`, `PLAN.md`, `PROGRESS.md`. Пересобран Docker Compose (`postgres`, `mailpit`, `api`, `frontend`). Живой smoke-прогон на **PostgreSQL 17** подтвердил: `/health/ready` → `ready/ok`, `/health/live` → `ok`, реальная SMTP-доставка письма подтверждения в **Mailpit** (`http://localhost:8025`), `/api/stats` (`30` дней), `/api/auth/sessions`, `/api/export/ics` (`BEGIN:VCALENDAR`), удаление тестового аккаунта.
- [x] **Этап 15 (`cbc316a`):** `recharts`, `ConfirmDialog`, `ToastContext` + Undo, навигация `/tasks` и `/stats` (мобильное меню «Ещё»), маршруты `?token=...` (`TokenActionPage`), полные переводы **RU / EN / FR**, skeleton shimmer.
- [x] **Этап 16 (`df3972a`):** расширены `types.ts` и `api/client.ts` под весь API v2; пер-датовые подзадачи в `TodayPage`/`CalendarPage`; `reorder` подзадач и CRUD напоминаний в `TaskModal`; `TrashPage` («Удалить навсегда» / «Очистить корзину»); все `window.confirm` заменены на `ConfirmDialog`.
- [x] **Этап 17 (`86005da`):** страницы **`/tasks`** (фильтры `from`/`to`/`overdueOnly`, сортировка, пагинация, bulk-операции) и **`/stats`** (KPI + графики **Recharts** с light/dark темой).
- [x] **Этап 18 (`2bd3326`):** `ProfilePage` (активные сессии, смена email, Web Push подписки, экспорт JSON/`.ics`, `webcal`-подписка), PWA `manifest.json` и Service Worker `sw.js`.
- [x] **Этап 19 (тестирование и приёмка Frontend v2):** подключены **React Testing Library** + `jsdom` (**`10 / 10`** Vitest-тестов), добавлен **Playwright** конфиг и E2E-сценарий (`e2e/app.spec.ts`), пересобран контейнер `frontend` в Docker Compose (`UI=200`, `MANIFEST=200`, `SW=200`, `MAILPIT=200`, `HEALTH_READY=ready/ok`).
- [x] **Этап 20 (подсветка слотов и `drag-to-select` в `WeekTimelineView`):** при наведении курсора показывается подсвеченный 30-минутный блок (шаг 15 мин), зажатие и протягивание выделяет произвольный диапазон `start – end` (отмена по `Escape`), передаётся в `TaskModal` (`defaultStartTime` + `defaultEndTime`). Тесты: **`11 / 11`**, `frontend` пересобран в Docker Compose (`:3000`).

## Выполненные этапы — Backend (`backend/`)
- [x] Каркас solution `backend/TimeManager.sln` и 6 проектов (`Domain`, `Data`, `Services`, `Api`, `UnitTests`, `IntegrationTests`)
- [x] Доменная модель (8 сущностей, 5 статусов, `RecurrenceRule`, `TaskOccurrenceOverride`, `Soft Delete`, `DomainRules`)
- [x] EF Core `AppDbContext`, конфигурации таблиц, индексы, query-фильтры Soft Delete, PostgreSQL-миграция `20261220213223_InitialCreate`
- [x] Безопасность: Argon2id пароли, JWT Access (15 мин) + Refresh Token (30 дн., SHA-256, ротация, защита от reuse), одноразовые токены верификации и сброса пароля, Rate Limiting, `ProblemDetails`
- [x] Бизнес-логика: `RecurrenceExpander` (DST-safe), `ConflictDetector`, `CalendarService` (виртуальный перенос просроченных без дублирования повторений), `CategoryService` (Unicode OrdinalIgnoreCase), `TaskService`, `SubtaskService`
- [x] API-контроллеры, Swagger/OpenAPI с Bearer `Authorize`, CORS (`Cors:AllowedOrigins`)
- [x] Перенос в `backend/` с обновлением `docker-compose.yml`, `backend/Dockerfile`, `backend/.dockerignore`, `README.md`, `SPEC.md`, `PLAN.md`
- [x] Тесты: `TimeManager.UnitTests` (**17 / 17**), `TimeManager.IntegrationTests` (**6 / 6**)
- [x] Git-репозиторий инициализирован, первый коммит backend API `62d7a74`

## Выполненные этапы — Frontend (`frontend/`)
- [x] Конфигурация Vite + React 19 + TypeScript + Tailwind CSS v4 + Nginx `Dockerfile` + `nginx.conf`
- [x] Локализация **RU / EN / FR** с переключателем и автоопределением языка браузера
- [x] Светлая / тёмная тема с переключателем (`@custom-variant dark`) и лёгким современным дизайном
- [x] API-клиент с автоматическим обновлением токенов (`refresh`) при `401`
- [x] Страницы: `Auth` (вход, регистрация с авто-часовым поясом, забыл/сброс пароля), `Today` (блок просроченных + статистика + фильтры + инлайн-подзадачи), `Calendar` (Месяц / Неделя / День + drag-and-drop перенос + `hasConflict`), `Categories`, `Trash`, `Profile`
- [x] `TaskModal` (создание/редактирование, весь день / интервал времени, цвет поверх категории, повторения, чек-лист подзадач)
- [x] `npm install`, `npm test` (**4 / 4**), `npm run build` (`tsc -b && vite build`) — без ошибок
- [x] Сборка и запуск всего стека в Docker Compose: `postgres` (`healthy`, `:5432`), `api` (`:8080`), `frontend` (`:3000`)
- [x] Живая HTTP-проверка стека: `UI_STATUS=200`, `PROXY_HEALTH=ok`, `CORS_STATUS=204`, полный цикл регистрация → категория → `/api/today` (`Europe/Berlin`) → удаление тестового аккаунта через Nginx-прокси прошёл успешно
- [ ] Визуальная проверка в Chrome через браузерного агента (не выполнена: не включён remote debugging в Chrome, `DevToolsActivePort` отсутствует)

## Замечания и ограничения
- Визуальный осмотр в Chrome можно провести напрямую, открыв http://localhost:3000 (либо включить `chrome://inspect/#remote-debugging`, если понадобится автоматический UI-прогон).
- При сборке .NET выводится внешнее транзитивное предупреждение `NU1903` для `Microsoft.Bcl.Cryptography 10.0.12` (зависимость стека JWT/.NET).
- Интеграционные тесты backend используют реляционный SQLite in-memory; сама PostgreSQL 17 проверена в Docker вместе с API и Nginx-прокси фронтенда.
