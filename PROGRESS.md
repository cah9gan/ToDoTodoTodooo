# PROGRESS.md — Журнал разработки TimeManager (v1)

Последнее обновление: 2026-12-20

## Текущий статус
- **Backend (`backend/`):** ✅ Перенесён в `backend/`, добавлен CORS, `23 / 23` тестов пройдено, работает в Docker с PostgreSQL 17 (`:8080`).
- **Frontend (`frontend/`):** ✅ Полностью реализован (React 19 + TypeScript + Vite + Tailwind CSS v4), **RU / EN / FR**, светлая/тёмная темы, `4 / 4` Vitest-тестов, чистый `npm run build`, запущен в Docker (`:3000`) с Nginx-прокси на API.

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
