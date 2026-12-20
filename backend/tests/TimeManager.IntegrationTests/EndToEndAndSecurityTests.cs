using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TimeManager.Data;
using TimeManager.Domain.Enums;
using TimeManager.Services.Contracts;

namespace TimeManager.IntegrationTests;

public sealed class EndToEndAndSecurityTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static HttpClient CreateAuthorizedClient(ApiWebApplicationFactory factory, string accessToken)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static async Task<AuthResponse> RegisterUserAsync(
        HttpClient client,
        string email,
        string password = "StrongPassword123!",
        string displayName = "Test User",
        string timeZoneId = "UTC")
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email, password, displayName, timeZoneId),
            JsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    [Fact]
    public async Task FullUserJourney_WorksEndToEnd()
    {
        using var factory = new ApiWebApplicationFactory();
        var anonClient = factory.CreateClient();

        // 1. Register & inspect database hashing guarantees
        const string rawPassword = "StrongPassword123!";
        var auth = await RegisterUserAsync(anonClient, "Alice@Example.com", rawPassword, "Alice", "UTC");
        Assert.Equal("alice@example.com", auth.User.Email);
        Assert.False(auth.User.IsEmailConfirmed);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbUser = await db.Users.SingleAsync(u => u.Id == auth.User.Id);
            Assert.StartsWith("$argon2id$", dbUser.PasswordHash);
            Assert.NotEqual(rawPassword, dbUser.PasswordHash);
            Assert.Equal("alice@example.com", dbUser.Email);

            var dbRefresh = await db.RefreshTokens.SingleAsync(t => t.UserId == auth.User.Id);
            Assert.Equal(64, dbRefresh.TokenHash.Length);
            Assert.NotEqual(auth.RefreshToken, dbRefresh.TokenHash);
        }

        // 2. Email verification (single-use)
        var verifyToken = factory.EmailSender.VerificationTokens["alice@example.com"];
        var verifyResp = await anonClient.PostAsJsonAsync("/api/auth/verify-email", new VerifyEmailRequest(verifyToken), JsonOptions);
        Assert.Equal(HttpStatusCode.NoContent, verifyResp.StatusCode);

        var verifyReuseResp = await anonClient.PostAsJsonAsync("/api/auth/verify-email", new VerifyEmailRequest(verifyToken), JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, verifyReuseResp.StatusCode);

        // 3. Refresh token rotation + grace window (15s) + reuse revocation after grace window
        var oldRefresh = auth.RefreshToken;
        var refreshResp = await anonClient.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(oldRefresh), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
        var refreshed = await refreshResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.NotNull(refreshed);
        Assert.NotEqual(oldRefresh, refreshed.RefreshToken);

        // Concurrent refresh within 15s grace window returns the same rotated pair
        factory.Clock.SetUtcNow(factory.Clock.GetUtcNow().AddSeconds(5));
        var graceResp = await anonClient.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(oldRefresh), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, graceResp.StatusCode);
        var graceRefreshed = await graceResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.Equal(refreshed.RefreshToken, graceRefreshed!.RefreshToken);

        // Reuse AFTER grace window expires must return 401 and revoke all sessions
        factory.Clock.SetUtcNow(factory.Clock.GetUtcNow().AddSeconds(20));
        var oldRefreshReuse = await anonClient.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(oldRefresh), JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefreshReuse.StatusCode);

        // Re-login because reusing a revoked refresh token revokes all active sessions (security guarantee!)
        var loginResp = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("alice@example.com", rawPassword), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var session = (await loginResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        var client = CreateAuthorizedClient(factory, session.AccessToken);

        // 4. Profile verified & update
        var profile = await client.GetFromJsonAsync<UserProfileResponse>("/api/profile", JsonOptions);
        Assert.NotNull(profile);
        Assert.True(profile.IsEmailConfirmed);

        var updateProfileResp = await client.PutAsJsonAsync("/api/profile", new UpdateProfileRequest("Alice Updated", "Europe/Berlin"), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, updateProfileResp.StatusCode);

        // 5. Category CRUD
        var catResp = await client.PostAsJsonAsync("/api/categories", new CreateCategoryRequest("Работа", "#3B82F6"), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, catResp.StatusCode);
        var category = (await catResp.Content.ReadFromJsonAsync<CategoryResponse>(JsonOptions))!;

        var dupCatResp = await client.PostAsJsonAsync("/api/categories", new CreateCategoryRequest("работа", "#EF4444"), JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, dupCatResp.StatusCode);

        // 6. Create tasks: overdue, completed past, all-day today, overlapping timed today, recurring daily
        // Factory clock is 2026-12-20T12:00:00Z (2026-12-20 in Europe/Berlin)
        var overdueResp = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Просроченная задача",
            "Должна перенестись на сегодня",
            true,
            new DateOnly(2026, 12, 18),
            null,
            null,
            TaskItemStatus.NotStarted,
            TaskPriority.High,
            category.Id,
            "#10B981", // overrides category color
            null,
            [new CreateSubtaskRequest("Шаг 1"), new CreateSubtaskRequest("Шаг 2")]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, overdueResp.StatusCode);
        var overdueTask = (await overdueResp.Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions))!;
        Assert.Equal("#10B981", overdueTask.EffectiveColorHex);
        Assert.Equal(2, overdueTask.Subtasks.Count);

        var completedPastResp = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Завершённая вчера",
            null,
            true,
            new DateOnly(2026, 12, 19),
            null,
            null,
            TaskItemStatus.Completed,
            TaskPriority.Low,
            category.Id,
            null,
            null,
            null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, completedPastResp.StatusCode);

        var timed1 = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Встреча А",
            null,
            false,
            null,
            new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero),
            TaskItemStatus.InProgress,
            TaskPriority.High,
            category.Id,
            null,
            null,
            null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, timed1.StatusCode);

        var timed2 = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Встреча Б",
            null,
            false,
            null,
            new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero),
            TaskItemStatus.NotStarted,
            TaskPriority.Medium,
            null,
            null,
            null,
            null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, timed2.StatusCode);

        var recurringResp = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Ежедневная привычка",
            null,
            true,
            new DateOnly(2026, 12, 18),
            null,
            null,
            TaskItemStatus.NotStarted,
            TaskPriority.Medium,
            category.Id,
            null,
            new RecurrenceRuleRequest(RecurrenceFrequency.Daily, 1),
            null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, recurringResp.StatusCode);
        var recurringTask = (await recurringResp.Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions))!;

        // 7. Check Today endpoint (overdue carry-over + no completed past + conflict detection + no duplicate missed recurrences)
        var today = await client.GetFromJsonAsync<TodayResponse>("/api/today", JsonOptions);
        Assert.NotNull(today);
        Assert.Equal(new DateOnly(2026, 12, 20), today.LocalDate);
        Assert.Equal(4, today.TotalCount); // overdue, meeting A, meeting B, 1 recurring occurrence
        Assert.Equal(1, today.OverdueCount);
        Assert.Equal(2, today.ConflictCount);

        var overdueItem = today.Items.Single(i => i.TaskId == overdueTask.Id);
        Assert.True(overdueItem.IsOverdue);
        Assert.Equal(new DateOnly(2026, 12, 18), overdueItem.OriginalDate);

        // 8. Override status for a single recurring occurrence date
        var occStatusResp = await client.PatchAsJsonAsync(
            $"/api/tasks/{recurringTask.Id}/status",
            new UpdateTaskStatusRequest(TaskItemStatus.Completed, new DateOnly(2026, 12, 20)),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, occStatusResp.StatusCode);

        var calendar = await client.GetFromJsonAsync<CalendarRangeResponse>(
            "/api/calendar?from=2026-12-20&to=2026-12-22", JsonOptions);
        Assert.NotNull(calendar);
        var rec20 = calendar.Items.Single(i => i.TaskId == recurringTask.Id && i.OccurrenceDate == new DateOnly(2026, 12, 20));
        var rec21 = calendar.Items.Single(i => i.TaskId == recurringTask.Id && i.OccurrenceDate == new DateOnly(2026, 12, 21));
        Assert.Equal(TaskItemStatus.Completed, rec20.Status);
        Assert.Equal(TaskItemStatus.NotStarted, rec21.Status);

        // 9. Subtask toggle
        var firstSubtaskId = overdueTask.Subtasks[0].Id;
        var toggleResp = await client.PatchAsync($"/api/tasks/{overdueTask.Id}/subtasks/{firstSubtaskId}/toggle", null);
        Assert.Equal(HttpStatusCode.OK, toggleResp.StatusCode);
        var toggledSub = await toggleResp.Content.ReadFromJsonAsync<SubtaskResponse>(JsonOptions);
        Assert.True(toggledSub!.IsCompleted);

        // 10. Soft delete & trash & restore
        var deleteResp = await client.DeleteAsync($"/api/tasks/{overdueTask.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var getDeletedResp = await client.GetAsync($"/api/tasks/{overdueTask.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getDeletedResp.StatusCode);

        var trash = await client.GetFromJsonAsync<IReadOnlyList<TaskItemResponse>>("/api/tasks/trash", JsonOptions);
        Assert.Contains(trash!, t => t.Id == overdueTask.Id);

        var restoreResp = await client.PostAsync($"/api/tasks/{overdueTask.Id}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restoreResp.StatusCode);

        var restoreAgainResp = await client.PostAsync($"/api/tasks/{overdueTask.Id}/restore", null);
        Assert.Equal(HttpStatusCode.Conflict, restoreAgainResp.StatusCode);

        // 11. Forgot / Reset password revokes existing sessions
        var forgotResp = await anonClient.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest("alice@example.com"), JsonOptions);
        Assert.Equal(HttpStatusCode.Accepted, forgotResp.StatusCode);

        var resetToken = factory.EmailSender.PasswordResetTokens["alice@example.com"];
        const string newPassword = "NewStrongPassword456!";
        var resetResp = await anonClient.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(resetToken, newPassword), JsonOptions);
        Assert.Equal(HttpStatusCode.NoContent, resetResp.StatusCode);

        var oldRefreshAfterReset = await anonClient.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(session.RefreshToken), JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefreshAfterReset.StatusCode);

        var oldPwdLogin = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("alice@example.com", rawPassword), JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPwdLogin.StatusCode);

        var newPwdLogin = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("alice@example.com", newPassword), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, newPwdLogin.StatusCode);
        var newSession = (await newPwdLogin.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;

        // 12. Logout & hard delete account
        var logoutResp = await anonClient.PostAsJsonAsync("/api/auth/logout", new LogoutRequest(newSession.RefreshToken), JsonOptions);
        Assert.Equal(HttpStatusCode.NoContent, logoutResp.StatusCode);

        var authedNew = CreateAuthorizedClient(factory, newSession.AccessToken);
        var delAccountResp = await authedNew.DeleteAsync("/api/profile");
        Assert.Equal(HttpStatusCode.NoContent, delAccountResp.StatusCode);

        var loginAfterDelete = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("alice@example.com", newPassword), JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, loginAfterDelete.StatusCode);
    }

    [Fact]
    public async Task UserIsolation_CannotAccessModifyOrDeleteOtherUsersData()
    {
        using var factory = new ApiWebApplicationFactory();
        var anon = factory.CreateClient();

        var alice = await RegisterUserAsync(anon, "alice@isolation.test");
        var bob = await RegisterUserAsync(anon, "bob@isolation.test");

        var aliceClient = CreateAuthorizedClient(factory, alice.AccessToken);
        var bobClient = CreateAuthorizedClient(factory, bob.AccessToken);

        var cat = await (await aliceClient.PostAsJsonAsync("/api/categories", new CreateCategoryRequest("Secret", "#111111"), JsonOptions))
            .Content.ReadFromJsonAsync<CategoryResponse>(JsonOptions);

        var task = await (await aliceClient.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Alice Private Task", null, true, new DateOnly(2026, 12, 20), null, null,
            TaskItemStatus.NotStarted, TaskPriority.High, cat!.Id, null, null,
            [new CreateSubtaskRequest("Private subtask")]), JsonOptions))
            .Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions);

        // Bob cannot see or mutate Alice's category/task/subtask
        Assert.Equal(HttpStatusCode.NotFound, (await bobClient.GetAsync($"/api/categories/{cat.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bobClient.DeleteAsync($"/api/categories/{cat.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bobClient.GetAsync($"/api/tasks/{task!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bobClient.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bobClient.PatchAsJsonAsync($"/api/tasks/{task.Id}/status", new UpdateTaskStatusRequest(TaskItemStatus.Completed), JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bobClient.PatchAsync($"/api/tasks/{task.Id}/subtasks/{task.Subtasks[0].Id}/toggle", null)).StatusCode);

        // Bob cannot reference Alice's category when creating his own task
        var crossCatResp = await bobClient.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Bob Task", null, true, new DateOnly(2026, 12, 20), null, null,
            TaskItemStatus.NotStarted, TaskPriority.Low, cat.Id, null, null, null), JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, crossCatResp.StatusCode);

        // Bob's lists are empty
        var bobToday = await bobClient.GetFromJsonAsync<TodayResponse>("/api/today", JsonOptions);
        Assert.Equal(0, bobToday!.TotalCount);
    }

    [Fact]
    public async Task TimeZoneBoundary_DeterminesOverduePerUser()
    {
        using var factory = new ApiWebApplicationFactory();
        // 2026-12-20 18:00 UTC == 2026-12-20 in UTC, 2026-12-21 03:00 in Asia/Tokyo
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 20, 18, 0, 0, TimeSpan.Zero));

        var anon = factory.CreateClient();
        var utcUser = await RegisterUserAsync(anon, "utc@tz.test", timeZoneId: "UTC");
        var tokyoUser = await RegisterUserAsync(anon, "tokyo@tz.test", timeZoneId: "Asia/Tokyo");

        var utcClient = CreateAuthorizedClient(factory, utcUser.AccessToken);
        var tokyoClient = CreateAuthorizedClient(factory, tokyoUser.AccessToken);

        await utcClient.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Dec 20 task", null, true, new DateOnly(2026, 12, 20), null, null,
            TaskItemStatus.NotStarted, TaskPriority.Medium, null, null, null, null), JsonOptions);

        await tokyoClient.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Dec 20 task", null, true, new DateOnly(2026, 12, 20), null, null,
            TaskItemStatus.NotStarted, TaskPriority.Medium, null, null, null, null), JsonOptions);

        var utcToday = await utcClient.GetFromJsonAsync<TodayResponse>("/api/today", JsonOptions);
        var tokyoToday = await tokyoClient.GetFromJsonAsync<TodayResponse>("/api/today", JsonOptions);

        Assert.Equal(new DateOnly(2026, 12, 20), utcToday!.LocalDate);
        Assert.Equal(0, utcToday.OverdueCount);

        Assert.Equal(new DateOnly(2026, 12, 21), tokyoToday!.LocalDate);
        Assert.Equal(1, tokyoToday.OverdueCount);
        Assert.Equal(new DateOnly(2026, 12, 20), tokyoToday.Items[0].OriginalDate);
    }

    [Fact]
    public async Task NegativeScenarios_ReturnProblemDetails()
    {
        using var factory = new ApiWebApplicationFactory();
        var anon = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/tasks")).StatusCode);

        anon.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.jwt.token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/tasks")).StatusCode);
        anon.DefaultRequestHeaders.Authorization = null;

        var weakPwd = await anon.PostAsJsonAsync("/api/auth/register", new RegisterRequest("weak@test.com", "123", "Weak", "UTC"), JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, weakPwd.StatusCode);

        var user = await RegisterUserAsync(anon, "neg@test.com");
        var dupEmail = await anon.PostAsJsonAsync("/api/auth/register", new RegisterRequest("NEG@test.com", "StrongPassword123!", "Dup", "UTC"), JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, dupEmail.StatusCode);

        var client = CreateAuthorizedClient(factory, user.AccessToken);

        // End before start
        var badInterval = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Bad", null, false, null,
            new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero),
            TaskItemStatus.NotStarted, TaskPriority.Low, null, null, null, null), JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badInterval.StatusCode);

        // Calendar invalid range
        var badRange = await client.GetAsync("/api/calendar?from=2026-12-25&to=2026-12-20");
        Assert.Equal(HttpStatusCode.BadRequest, badRange.StatusCode);

        // Double delete
        var created = await (await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "ToDelete", null, true, new DateOnly(2026, 12, 20), null, null,
            TaskItemStatus.NotStarted, TaskPriority.Low, null, null, null, null), JsonOptions))
            .Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/tasks/{created!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/tasks/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task Swagger_ReturnsValidOpenApiDocumentWithBearerAuth()
    {
        using var factory = new ApiWebApplicationFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal("TimeManager API", root.GetProperty("info").GetProperty("title").GetString());
        Assert.True(root.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _));
        Assert.True(root.GetProperty("paths").TryGetProperty("/api/auth/login", out _));
        Assert.True(root.GetProperty("paths").TryGetProperty("/api/tasks", out _));
        Assert.True(root.GetProperty("paths").TryGetProperty("/api/today", out _));
        Assert.True(root.GetProperty("paths").TryGetProperty("/api/calendar", out _));
    }

    [Fact]
    public async Task RateLimiting_Enforces429OnAuthEndpoints()
    {
        using var factory = new ApiWebApplicationFactory(disableRateLimiting: false, authPermitLimit: 2);
        var client = factory.CreateClient();

        var r1 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@test.com", "WrongPass123!"), JsonOptions);
        var r2 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@test.com", "WrongPass123!"), JsonOptions);
        var r3 = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@test.com", "WrongPass123!"), JsonOptions);

        Assert.Equal(HttpStatusCode.Unauthorized, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, r2.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, r3.StatusCode);
    }

    [Fact]
    public async Task RecurringOccurrenceOverride_ReschedulesSkipsAndResetsWithoutMutatingSeries()
    {
        using var factory = new ApiWebApplicationFactory();
        var anon = factory.CreateClient();
        var auth = await RegisterUserAsync(anon, "series@test.com", timeZoneId: "UTC");
        var client = CreateAuthorizedClient(factory, auth.AccessToken);

        // Yearly-planned weekly Monday task at 09:00–10:00 UTC starting 2026-12-21
        var createResp = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Еженедельный созвон",
            null,
            false,
            null,
            new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.Zero),
            TaskItemStatus.NotStarted,
            TaskPriority.Medium,
            null,
            "#3B82F6",
            new RecurrenceRuleRequest(RecurrenceFrequency.Weekly, 1, [DayOfWeek.Monday]),
            null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var task = (await createResp.Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions))!;

        // 1. Invalid occurrence date (Tuesday is not part of the series) -> 400
        var invalidResp = await client.PutAsJsonAsync(
            $"/api/tasks/{task.Id}/occurrences/2026-12-22",
            new UpsertOccurrenceOverrideRequest(IsSkipped: true),
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);

        // 2. Reschedule only 2026-12-21 (Mon 09:00–10:00) -> 2026-12-23 (Wed 14:15–15:15)
        var moveResp = await client.PutAsJsonAsync(
            $"/api/tasks/{task.Id}/occurrences/2026-12-21",
            new UpsertOccurrenceOverrideRequest(
                RescheduledStartDate: new DateOnly(2026, 12, 23),
                RescheduledStartAtUtc: new DateTimeOffset(2026, 12, 23, 14, 15, 0, TimeSpan.Zero),
                RescheduledEndAtUtc: new DateTimeOffset(2026, 12, 23, 15, 15, 0, TimeSpan.Zero)),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, moveResp.StatusCode);

        var weekCal = await client.GetFromJsonAsync<CalendarRangeResponse>(
            "/api/calendar?from=2026-12-21&to=2026-12-28", JsonOptions);
        Assert.NotNull(weekCal);

        // Original Monday 2026-12-21 is gone; moved occurrence is on Wednesday 2026-12-23
        Assert.DoesNotContain(weekCal.Items, i => i.TaskId == task.Id && i.OccurrenceDate == new DateOnly(2026, 12, 21));
        var moved = Assert.Single(weekCal.Items, i => i.TaskId == task.Id && i.OccurrenceDate == new DateOnly(2026, 12, 23));
        Assert.True(moved.IsRescheduled);
        Assert.Equal(new DateOnly(2026, 12, 21), moved.OriginalDate);
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 14, 15, 0, TimeSpan.Zero), moved.StartAtUtc);

        // Next Monday (and rest of the year) is completely unchanged
        var nextMon = Assert.Single(weekCal.Items, i => i.TaskId == task.Id && i.OccurrenceDate == new DateOnly(2026, 12, 28));
        Assert.False(nextMon.IsRescheduled);
        Assert.Equal(new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero), nextMon.StartAtUtc);

        // 3. Re-move that already-rescheduled occurrence using originalDate (2026-12-21) -> Thursday 16:00
        var moveAgainResp = await client.PutAsJsonAsync(
            $"/api/tasks/{task.Id}/occurrences/2026-12-21",
            new UpsertOccurrenceOverrideRequest(
                RescheduledStartDate: new DateOnly(2026, 12, 24),
                RescheduledStartAtUtc: new DateTimeOffset(2026, 12, 24, 16, 0, 0, TimeSpan.Zero),
                RescheduledEndAtUtc: new DateTimeOffset(2026, 12, 24, 17, 0, 0, TimeSpan.Zero)),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, moveAgainResp.StatusCode);

        var afterReMove = await client.GetFromJsonAsync<CalendarRangeResponse>(
            "/api/calendar?from=2026-12-21&to=2026-12-27", JsonOptions);
        var movedThu = Assert.Single(afterReMove!.Items, i => i.TaskId == task.Id);
        Assert.Equal(new DateOnly(2026, 12, 24), movedThu.OccurrenceDate);
        Assert.Equal(new DateOnly(2026, 12, 21), movedThu.OriginalDate);

        // 4. Skip 2026-12-28
        var skipResp = await client.PutAsJsonAsync(
            $"/api/tasks/{task.Id}/occurrences/2026-12-28",
            new UpsertOccurrenceOverrideRequest(IsSkipped: true),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, skipResp.StatusCode);

        var afterSkip = await client.GetFromJsonAsync<CalendarRangeResponse>(
            "/api/calendar?from=2026-12-28&to=2027-01-04", JsonOptions);
        var jan4 = Assert.Single(afterSkip!.Items, i => i.TaskId == task.Id);
        Assert.Equal(new DateOnly(2027, 1, 4), jan4.OccurrenceDate);

        // 5. Reset 2026-12-21 back to series schedule
        var resetResp = await client.DeleteAsync($"/api/tasks/{task.Id}/occurrences/2026-12-21");
        Assert.Equal(HttpStatusCode.NoContent, resetResp.StatusCode);

        var afterReset = await client.GetFromJsonAsync<CalendarRangeResponse>(
            "/api/calendar?from=2026-12-21&to=2026-12-27", JsonOptions);
        var restoredMon = Assert.Single(afterReset!.Items, i => i.TaskId == task.Id);
        Assert.Equal(new DateOnly(2026, 12, 21), restoredMon.OccurrenceDate);
        Assert.False(restoredMon.IsRescheduled);
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero), restoredMon.StartAtUtc);
    }

    [Fact]
    public async Task HealthEndpoints_AndTimeZoneChangeRecalculatesTaskStartDate()
    {
        using var factory = new ApiWebApplicationFactory();
        var anon = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/health/ready")).StatusCode);

        // 2026-12-20 22:00 UTC == 2026-12-20 in UTC, 2026-12-21 07:00 in Asia/Tokyo
        var auth = await RegisterUserAsync(anon, "tzchange@test.com", timeZoneId: "UTC");
        var client = CreateAuthorizedClient(factory, auth.AccessToken);

        var createResp = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Late UTC Meeting",
            null,
            false,
            null,
            new DateTimeOffset(2026, 12, 20, 22, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 23, 0, 0, TimeSpan.Zero),
            TaskItemStatus.NotStarted,
            TaskPriority.Medium,
            null,
            null,
            null,
            null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var task = (await createResp.Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions))!;
        Assert.Equal(new DateOnly(2026, 12, 20), task.StartDate);

        // Switch user timezone to Asia/Tokyo -> StartDate must shift to 2026-12-21
        var profileResp = await client.PutAsJsonAsync("/api/profile", new UpdateProfileRequest("TZ User", "Asia/Tokyo"), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, profileResp.StatusCode);

        var reloaded = await client.GetFromJsonAsync<TaskItemResponse>($"/api/tasks/{task.Id}", JsonOptions);
        Assert.Equal(new DateOnly(2026, 12, 21), reloaded!.StartDate);

        var calDec21 = await client.GetFromJsonAsync<CalendarRangeResponse>(
            "/api/calendar?from=2026-12-21&to=2026-12-21", JsonOptions);
        Assert.Contains(calDec21!.Items, i => i.TaskId == task.Id);
    }

    [Fact]
    public async Task TokenCleanupService_RemovesOldExpiredAndRevokedTokensOnly()
    {
        using var factory = new ApiWebApplicationFactory();
        var anon = factory.CreateClient();
        var session = await RegisterUserAsync(anon, "cleanup@test.com");

        // Logout revokes the first refresh token; register another active session
        await anon.PostAsJsonAsync("/api/auth/logout", new LogoutRequest(session.RefreshToken), JsonOptions);
        factory.Clock.SetUtcNow(factory.Clock.GetUtcNow().AddDays(10));
        var activeLogin = await (await anon.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("cleanup@test.com", "StrongPassword123!"),
            JsonOptions)).Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.NotNull(activeLogin);

        using var scope = factory.Services.CreateScope();
        var cleanup = scope.ServiceProvider.GetRequiredService<TimeManager.Services.Services.ITokenCleanupService>();
        var deleted = await cleanup.CleanupExpiredTokensAsync();
        Assert.True(deleted >= 1);

        // Active session token still works after cleanup
        var refreshResp = await anon.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(activeLogin.RefreshToken), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, refreshResp.StatusCode);
    }

    [Fact]
    public async Task Stage10_TrashPurgeFiltersBulkReorderAndPerDateSubtasks()
    {
        using var factory = new ApiWebApplicationFactory();
        var anon = factory.CreateClient();
        var auth = await RegisterUserAsync(anon, "stage10@test.com", timeZoneId: "UTC");
        var client = CreateAuthorizedClient(factory, auth.AccessToken);

        // Create tasks across dates and priorities
        var overdueTask = await (await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Old overdue", null, true, new DateOnly(2026, 12, 18), null, null,
            TaskItemStatus.NotStarted, TaskPriority.Low, null, null, null, null), JsonOptions))
            .Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions);

        var t1 = await (await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Alpha", null, true, new DateOnly(2026, 12, 20), null, null,
            TaskItemStatus.NotStarted, TaskPriority.High, null, null, null,
            [new CreateSubtaskRequest("Step A", 0), new CreateSubtaskRequest("Step B", 1)]), JsonOptions))
            .Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions);

        var recurring = await (await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Daily Check", null, true, new DateOnly(2026, 12, 20), null, null,
            TaskItemStatus.NotStarted, TaskPriority.Medium, null, null,
            new RecurrenceRuleRequest(RecurrenceFrequency.Daily, 1),
            [new CreateSubtaskRequest("Brush teeth", 0)]), JsonOptions))
            .Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions);

        // 1. Filters: overdueOnly + date range + sort
        var overduePage = await client.GetFromJsonAsync<PagedResult<TaskItemResponse>>("/api/tasks?overdueOnly=true", JsonOptions);
        Assert.Single(overduePage!.Items);
        Assert.Equal(overdueTask!.Id, overduePage.Items[0].Id);

        var rangePage = await client.GetFromJsonAsync<PagedResult<TaskItemResponse>>(
            "/api/tasks?from=2026-12-20&to=2026-12-20&sortBy=priority&sortDir=desc", JsonOptions);
        Assert.Equal(2, rangePage!.TotalCount);
        Assert.Equal(t1!.Id, rangePage.Items[0].Id); // High priority first

        // 2. Subtask reorder
        var reorderResp = await client.PutAsJsonAsync(
            $"/api/tasks/{t1.Id}/subtasks/reorder",
            new ReorderSubtasksRequest([
                new SubtaskSortOrderItem(t1.Subtasks[1].Id, 0),
                new SubtaskSortOrderItem(t1.Subtasks[0].Id, 1)
            ]),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, reorderResp.StatusCode);
        var reordered = (await reorderResp.Content.ReadFromJsonAsync<IReadOnlyList<SubtaskResponse>>(JsonOptions))!;
        Assert.Equal("Step B", reordered[0].Title);
        Assert.Equal("Step A", reordered[1].Title);

        // 3. Per-date recurring subtask toggle
        var subId = recurring!.Subtasks[0].Id;
        var toggleDec20 = await client.PatchAsync($"/api/tasks/{recurring.Id}/subtasks/{subId}/toggle?occurrenceDate=2026-12-20", null);
        Assert.Equal(HttpStatusCode.OK, toggleDec20.StatusCode);
        Assert.True((await toggleDec20.Content.ReadFromJsonAsync<SubtaskResponse>(JsonOptions))!.IsCompleted);

        var cal = await client.GetFromJsonAsync<CalendarRangeResponse>("/api/calendar?from=2026-12-20&to=2026-12-21", JsonOptions);
        var occ20 = cal!.Items.Single(i => i.TaskId == recurring.Id && i.OccurrenceDate == new DateOnly(2026, 12, 20));
        var occ21 = cal.Items.Single(i => i.TaskId == recurring.Id && i.OccurrenceDate == new DateOnly(2026, 12, 21));
        Assert.True(occ20.Subtasks[0].IsCompleted);
        Assert.False(occ21.Subtasks[0].IsCompleted);

        // 4. Bulk status + reschedule + delete
        var bulkStatus = await client.PostAsJsonAsync("/api/tasks/bulk/status",
            new BulkTaskStatusRequest([overdueTask.Id, t1.Id], TaskItemStatus.InProgress), JsonOptions);
        Assert.Equal(2, (await bulkStatus.Content.ReadFromJsonAsync<BulkOperationResponse>(JsonOptions))!.AffectedCount);

        var bulkMove = await client.PostAsJsonAsync("/api/tasks/bulk/reschedule",
            new BulkTaskRescheduleRequest([t1.Id], DayOffset: 3), JsonOptions);
        Assert.Equal(1, (await bulkMove.Content.ReadFromJsonAsync<BulkOperationResponse>(JsonOptions))!.AffectedCount);
        Assert.Equal(new DateOnly(2026, 12, 23), (await client.GetFromJsonAsync<TaskItemResponse>($"/api/tasks/{t1.Id}", JsonOptions))!.StartDate);

        // Permanent delete fails for active task (409 Conflict)
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/tasks/{t1.Id}/permanent")).StatusCode);

        // Bulk soft delete -> permanent delete one -> purge remaining trash
        var bulkDel = await client.PostAsJsonAsync("/api/tasks/bulk/delete",
            new BulkTaskDeleteRequest([overdueTask.Id, t1.Id]), JsonOptions);
        Assert.Equal(2, (await bulkDel.Content.ReadFromJsonAsync<BulkOperationResponse>(JsonOptions))!.AffectedCount);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/tasks/{t1.Id}/permanent")).StatusCode);
        var purge = await (await client.DeleteAsync("/api/tasks/trash")).Content.ReadFromJsonAsync<TrashPurgeResponse>(JsonOptions);
        Assert.Equal(1, purge!.DeletedCount);

        var emptyTrash = await client.GetFromJsonAsync<IReadOnlyList<TaskItemResponse>>("/api/tasks/trash", JsonOptions);
        Assert.Empty(emptyTrash!);
    }

    [Fact]
    public async Task Stage11_SessionsManagementAndEmailChangeFlow()
    {
        using var factory = new ApiWebApplicationFactory();
        var anon = factory.CreateClient();
        anon.DefaultRequestHeaders.UserAgent.ParseAdd("TestBrowser/1.0");

        var session1 = await RegisterUserAsync(anon, "oldmail@test.com");
        var session2 = await (await anon.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("oldmail@test.com", "StrongPassword123!"),
            JsonOptions)).Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.NotNull(session2);

        // 1. Sessions list marks current session and captures User-Agent
        var client = CreateAuthorizedClient(factory, session2.AccessToken);
        client.DefaultRequestHeaders.Add("X-Refresh-Token", session2.RefreshToken);
        var sessions = await client.GetFromJsonAsync<IReadOnlyList<SessionResponse>>("/api/auth/sessions", JsonOptions);
        Assert.NotNull(sessions);
        Assert.Equal(2, sessions.Count);
        Assert.Single(sessions, s => s.IsCurrent);
        Assert.All(sessions, s => Assert.Contains("TestBrowser", s.UserAgent));

        // Revoke only the other session
        var otherSession = sessions.Single(s => !s.IsCurrent);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/auth/sessions/{otherSession.Id}")).StatusCode);

        // Advance past grace window and confirm session1 is dead while session2 is still alive
        factory.Clock.SetUtcNow(factory.Clock.GetUtcNow().AddSeconds(20));
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(session1.RefreshToken), JsonOptions)).StatusCode);

        // 2. Email change requires current password, stores PendingEmail, sends token to new email & notifies old email
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/profile/change-email", new ChangeEmailRequest("WrongPass!", "newmail@test.com"), JsonOptions)).StatusCode);

        var changeResp = await client.PostAsJsonAsync(
            "/api/profile/change-email",
            new ChangeEmailRequest("StrongPassword123!", "newmail@test.com"),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, changeResp.StatusCode);
        var pendingProfile = (await changeResp.Content.ReadFromJsonAsync<UserProfileResponse>(JsonOptions))!;
        Assert.Equal("newmail@test.com", pendingProfile.PendingEmail);

        var changeToken = factory.EmailSender.EmailChangeTokens["newmail@test.com"];
        Assert.Equal(HttpStatusCode.NoContent,
            (await anon.PostAsJsonAsync("/api/auth/confirm-email-change", new ConfirmEmailChangeRequest(changeToken), JsonOptions)).StatusCode);

        var updatedProfile = await client.GetFromJsonAsync<UserProfileResponse>("/api/profile", JsonOptions);
        Assert.Equal("newmail@test.com", updatedProfile!.Email);
        Assert.Null(updatedProfile.PendingEmail);
        Assert.True(updatedProfile.IsEmailConfirmed);
        Assert.Contains(factory.EmailSender.EmailChangedNotifications, n => n.OldEmail == "oldmail@test.com" && n.NewEmail == "newmail@test.com");
    }

    [Fact]
    public async Task Stage12_RemindersDispatchIdempotentlyAndCleanupExpiredPushSubscriptions()
    {
        using var factory = new ApiWebApplicationFactory();
        // 2026-12-20 08:45 UTC
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 20, 8, 45, 0, TimeSpan.Zero));
        var anon = factory.CreateClient();
        var auth = await RegisterUserAsync(anon, "remind@test.com", timeZoneId: "UTC");
        var client = CreateAuthorizedClient(factory, auth.AccessToken);

        // VAPID key & push subscriptions (one active, one expired)
        var vapid = await client.GetFromJsonAsync<VapidPublicKeyResponse>("/api/push-subscriptions/public-key", JsonOptions);
        Assert.True(vapid!.IsConfigured);

        var activeSub = await (await client.PostAsJsonAsync("/api/push-subscriptions",
            new CreatePushSubscriptionRequest("https://push.example/active", "p256dh-1", "auth-1"), JsonOptions))
            .Content.ReadFromJsonAsync<PushSubscriptionResponse>(JsonOptions);
        var expiredSub = await (await client.PostAsJsonAsync("/api/push-subscriptions",
            new CreatePushSubscriptionRequest("https://push.example/expired", "p256dh-2", "auth-2"), JsonOptions))
            .Content.ReadFromJsonAsync<PushSubscriptionResponse>(JsonOptions);
        factory.WebPushSender.ExpiredEndpoints["https://push.example/expired"] = true;
        Assert.NotNull(activeSub);
        Assert.NotNull(expiredSub);

        // Create timed task at 09:00–10:00 UTC with Email + WebPush reminders 15m before (due at 08:45 UTC)
        var task = await (await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Standup", null, false, null,
            new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
            TaskItemStatus.NotStarted, TaskPriority.High, null, null, null, null), JsonOptions))
            .Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(
            $"/api/tasks/{task!.Id}/reminders",
            new CreateReminderRequest(ReminderChannel.Email, OffsetMinutesBefore: 15), JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(
            $"/api/tasks/{task.Id}/reminders",
            new CreateReminderRequest(ReminderChannel.WebPush, OffsetMinutesBefore: 15), JsonOptions)).StatusCode);

        // Create skipped recurring all-day task with default 09:00 reminder (must NOT fire)
        var recurring = await (await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Skipped Habit", null, true, new DateOnly(2026, 12, 20), null, null,
            TaskItemStatus.NotStarted, TaskPriority.Low, null, null,
            new RecurrenceRuleRequest(RecurrenceFrequency.Daily, 1), null), JsonOptions))
            .Content.ReadFromJsonAsync<TaskItemResponse>(JsonOptions);
        await client.PostAsJsonAsync(
            $"/api/tasks/{recurring!.Id}/reminders",
            new CreateReminderRequest(ReminderChannel.Email), JsonOptions);
        await client.PutAsJsonAsync(
            $"/api/tasks/{recurring.Id}/occurrences/2026-12-20",
            new UpsertOccurrenceOverrideRequest(IsSkipped: true), JsonOptions);

        // Dispatch once -> 2 notifications (Email + WebPush for Standup)
        using (var scope = factory.Services.CreateScope())
        {
            var dispatcher = scope.ServiceProvider.GetRequiredService<TimeManager.Services.Services.IReminderDispatcher>();
            Assert.Equal(2, await dispatcher.DispatchDueRemindersAsync());
            // Second run must be idempotent -> 0 notifications
            Assert.Equal(0, await dispatcher.DispatchDueRemindersAsync());
        }

        Assert.Single(factory.EmailSender.ReminderEmails, e => e.Email == "remind@test.com" && e.Subject.Contains("Standup"));
        Assert.Single(factory.WebPushSender.Sent, p => p.Endpoint == "https://push.example/active");

        // Expired push subscription must be auto-removed
        var remainingSubs = await client.GetFromJsonAsync<IReadOnlyList<PushSubscriptionResponse>>("/api/push-subscriptions", JsonOptions);
        Assert.NotNull(remainingSubs);
        Assert.Single(remainingSubs);
        Assert.Equal("https://push.example/active", remainingSubs[0].Endpoint);
    }

    [Fact]
    public async Task Stage13_StatsJsonBackupIcsExportAndWebcalFeed()
    {
        using var factory = new ApiWebApplicationFactory();
        // 2026-12-20 12:00 UTC
        var anon = factory.CreateClient();
        var auth = await RegisterUserAsync(anon, "stats@test.com", timeZoneId: "UTC");
        var client = CreateAuthorizedClient(factory, auth.AccessToken);

        var cat = await (await client.PostAsJsonAsync("/api/categories", new CreateCategoryRequest("Work", "#3B82F6"), JsonOptions))
            .Content.ReadFromJsonAsync<CategoryResponse>(JsonOptions);

        await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Done yesterday", "Line 1\nLine 2; comma, here", true, new DateOnly(2026, 12, 19), null, null,
            TaskItemStatus.Completed, TaskPriority.High, cat!.Id, null, null, null), JsonOptions);
        await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Overdue task", null, true, new DateOnly(2026, 12, 18), null, null,
            TaskItemStatus.NotStarted, TaskPriority.Medium, cat.Id, null, null, null), JsonOptions);
        await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(
            "Today timed", null, false, null,
            new DateTimeOffset(2026, 12, 20, 14, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero),
            TaskItemStatus.InProgress, TaskPriority.Low, null, null, null, null), JsonOptions);

        // 1. Stats
        var stats = await client.GetFromJsonAsync<StatsResponse>("/api/stats?from=2026-12-18&to=2026-12-20", JsonOptions);
        Assert.NotNull(stats);
        Assert.Equal(3, stats.Summary.TotalPlanned);
        Assert.Equal(1, stats.Summary.Completed);
        Assert.Equal(1, stats.Summary.Overdue);
        Assert.Equal(33.3, stats.Summary.CompletionRate);
        Assert.Equal(3, stats.Daily.Count);
        Assert.Contains(stats.ByCategory, c => c.Name == "Work" && c.Total == 2 && c.Completed == 1);
        Assert.Contains(stats.ByCategory, c => c.CategoryId == null && c.Total == 1);

        // 2. JSON export contains no password hash or secrets
        var jsonRaw = await client.GetStringAsync("/api/export/json");
        Assert.DoesNotContain("argon2id", jsonRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", jsonRaw, StringComparison.OrdinalIgnoreCase);
        var backup = JsonSerializer.Deserialize<JsonBackupResponse>(jsonRaw, JsonOptions);
        Assert.Equal(2, backup!.SchemaVersion);
        Assert.Equal(3, backup.Tasks.Count);
        Assert.Single(backup.Categories);

        // 3. ICS export (RFC 5545 escaping + CRLF)
        var ics = await client.GetStringAsync("/api/export/ics?from=2026-12-18&to=2026-12-20");
        Assert.Contains("BEGIN:VCALENDAR\r\n", ics);
        Assert.Contains("SUMMARY:Done yesterday", ics);
        Assert.Contains("DESCRIPTION:Line 1\\nLine 2\\; comma\\, here", ics);
        Assert.Contains("DTSTART:20261220T140000Z", ics);

        // 4. Webcal feed token issue -> anonymous fetch -> revoke -> 404
        var feedToken = await (await client.PostAsync("/api/calendar/feed-token", null))
            .Content.ReadFromJsonAsync<CalendarFeedTokenResponse>(JsonOptions);
        Assert.NotNull(feedToken);
        Assert.StartsWith("webcal://", feedToken.WebcalUrl);

        var feedResp = await anon.GetAsync($"/api/calendar/feed/{feedToken.Token}.ics");
        Assert.Equal(HttpStatusCode.OK, feedResp.StatusCode);
        Assert.Contains("BEGIN:VCALENDAR", await feedResp.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/calendar/feed-token")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/api/calendar/feed/{feedToken.Token}.ics")).StatusCode);
    }
}
