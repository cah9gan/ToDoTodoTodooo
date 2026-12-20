using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Exceptions;
using TimeManager.Domain.Validation;
using TimeManager.Services.Contracts;

namespace TimeManager.Services.Services;

public interface ITaskService
{
    Task<PagedResult<TaskItemResponse>> GetTasksAsync(Guid userId, TaskFilterQuery query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TaskItemResponse>> GetTrashAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<TaskItemResponse> GetByIdAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default);
    Task<TaskItemResponse> CreateAsync(Guid userId, CreateTaskRequest request, CancellationToken cancellationToken = default);
    Task<TaskItemResponse> UpdateAsync(Guid userId, Guid taskId, UpdateTaskRequest request, CancellationToken cancellationToken = default);
    Task<TaskItemResponse> UpdateStatusAsync(Guid userId, Guid taskId, UpdateTaskStatusRequest request, CancellationToken cancellationToken = default);
    Task<OccurrenceOverrideResponse> UpsertOccurrenceOverrideAsync(Guid userId, Guid taskId, DateOnly occurrenceDate, UpsertOccurrenceOverrideRequest request, CancellationToken cancellationToken = default);
    Task DeleteOccurrenceOverrideAsync(Guid userId, Guid taskId, DateOnly occurrenceDate, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default);
    Task<TaskItemResponse> RestoreAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default);
    Task PermanentDeleteAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default);
    Task<TrashPurgeResponse> PurgeTrashAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<BulkOperationResponse> BulkUpdateStatusAsync(Guid userId, BulkTaskStatusRequest request, CancellationToken cancellationToken = default);
    Task<BulkOperationResponse> BulkRescheduleAsync(Guid userId, BulkTaskRescheduleRequest request, CancellationToken cancellationToken = default);
    Task<BulkOperationResponse> BulkDeleteAsync(Guid userId, BulkTaskDeleteRequest request, CancellationToken cancellationToken = default);
}

public sealed class TaskService : ITaskService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;

    public TaskService(AppDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<PagedResult<TaskItemResponse>> GetTasksAsync(
        Guid userId,
        TaskFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var dbQuery = _db.Tasks
            .AsNoTracking()
            .Include(t => t.Category)
            .Include(t => t.RecurrenceRule)
            .Include(t => t.Subtasks.OrderBy(s => s.SortOrder))
            .Where(t => t.UserId == userId);

        if (query.Status.HasValue)
        {
            dbQuery = dbQuery.Where(t => t.Status == query.Status.Value);
        }

        if (query.Priority.HasValue)
        {
            dbQuery = dbQuery.Where(t => t.Priority == query.Priority.Value);
        }

        if (query.CategoryId.HasValue)
        {
            dbQuery = dbQuery.Where(t => t.CategoryId == query.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            dbQuery = dbQuery.Where(t =>
                t.Title.ToLower().Contains(term) ||
                (t.Description != null && t.Description.ToLower().Contains(term)));
        }

        if (query.From.HasValue)
        {
            var from = query.From.Value;
            dbQuery = dbQuery.Where(t => t.StartDate >= from);
        }

        if (query.To.HasValue)
        {
            var to = query.To.Value;
            dbQuery = dbQuery.Where(t => t.StartDate <= to);
        }

        if (query.OverdueOnly == true)
        {
            var userTimeZone = await GetUserTimeZoneAsync(userId, cancellationToken);
            var todayLocal = DomainRules.ToLocalDate(_timeProvider.GetUtcNow(), userTimeZone);
            dbQuery = dbQuery.Where(t =>
                t.RecurrenceRule == null &&
                t.StartDate < todayLocal &&
                t.Status != TaskItemStatus.Completed &&
                t.Status != TaskItemStatus.Cancelled);
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var isAsc = string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        var sortBy = query.SortBy?.Trim().ToLowerInvariant();
        IOrderedQueryable<TaskItem> ordered = sortBy switch
        {
            "createdat" => isAsc ? dbQuery.OrderBy(t => t.CreatedAtUtc) : dbQuery.OrderByDescending(t => t.CreatedAtUtc),
            "updatedat" => isAsc ? dbQuery.OrderBy(t => t.UpdatedAtUtc) : dbQuery.OrderByDescending(t => t.UpdatedAtUtc),
            "priority" => isAsc
                ? dbQuery.OrderBy(t => t.Priority == TaskPriority.Low ? 0 : t.Priority == TaskPriority.Medium ? 1 : 2)
                : dbQuery.OrderByDescending(t => t.Priority == TaskPriority.Low ? 0 : t.Priority == TaskPriority.Medium ? 1 : 2),
            "title" => isAsc ? dbQuery.OrderBy(t => t.Title) : dbQuery.OrderByDescending(t => t.Title),
            _ => isAsc
                ? dbQuery.OrderBy(t => t.StartDate).ThenBy(t => t.StartAtUtc).ThenByDescending(t => t.Priority)
                : dbQuery.OrderByDescending(t => t.StartDate).ThenBy(t => t.StartAtUtc).ThenByDescending(t => t.Priority)
        };

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TaskItemResponse>(items.Select(Map).ToList(), page, pageSize, totalCount);
    }

    public async Task<IReadOnlyList<TaskItemResponse>> GetTrashAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var deleted = await _db.Tasks
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(t => t.Category)
            .Include(t => t.RecurrenceRule)
            .Include(t => t.Subtasks.OrderBy(s => s.SortOrder))
            .Where(t => t.UserId == userId && t.IsDeleted)
            .OrderByDescending(t => t.DeletedAtUtc)
            .ToListAsync(cancellationToken);

        return deleted.Select(Map).ToList();
    }

    public async Task<TaskItemResponse> GetByIdAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default)
    {
        var task = await _db.Tasks
            .AsNoTracking()
            .Include(t => t.Category)
            .Include(t => t.RecurrenceRule)
            .Include(t => t.Subtasks.OrderBy(s => s.SortOrder))
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Task was not found.");

        return Map(task);
    }

    public async Task<TaskItemResponse> CreateAsync(Guid userId, CreateTaskRequest request, CancellationToken cancellationToken = default)
    {
        var userTimeZone = await GetUserTimeZoneAsync(userId, cancellationToken);
        var (startDate, startAtUtc, endAtUtc) = ValidateTaskFields(
            request.Title,
            request.Description,
            request.IsAllDay,
            request.StartDate,
            request.StartAtUtc,
            request.EndAtUtc,
            request.Status,
            request.Priority,
            request.ColorHex,
            request.Recurrence,
            userTimeZone);

        Category? category = null;
        if (request.CategoryId.HasValue)
        {
            category = await EnsureUserCategoryAsync(userId, request.CategoryId.Value, cancellationToken);
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var task = new TaskItem
        {
            UserId = userId,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsAllDay = request.IsAllDay,
            StartDate = startDate,
            StartAtUtc = startAtUtc,
            EndAtUtc = endAtUtc,
            Status = request.Status,
            Priority = request.Priority,
            CategoryId = category?.Id,
            Category = category,
            ColorHex = DomainRules.NormalizeHexColor(request.ColorHex),
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        if (request.Recurrence is not null)
        {
            task.RecurrenceRule = BuildRecurrenceRule(task.Id, request.Recurrence, startDate);
        }

        if (request.Subtasks is not null)
        {
            var defaultOrder = 0;
            foreach (var sub in request.Subtasks)
            {
                if (string.IsNullOrWhiteSpace(sub.Title) || sub.Title.Trim().Length > 200)
                {
                    throw new ValidationAppException("Subtask title must be between 1 and 200 characters.");
                }

                task.Subtasks.Add(new SubtaskItem
                {
                    TaskItemId = task.Id,
                    Title = sub.Title.Trim(),
                    SortOrder = sub.SortOrder ?? defaultOrder,
                    CreatedAtUtc = nowUtc,
                    UpdatedAtUtc = nowUtc
                });
                defaultOrder++;
            }
        }

        _db.Tasks.Add(task);
        await _db.SaveChangesAsync(cancellationToken);

        return Map(task);
    }

    public async Task<TaskItemResponse> UpdateAsync(Guid userId, Guid taskId, UpdateTaskRequest request, CancellationToken cancellationToken = default)
    {
        var userTimeZone = await GetUserTimeZoneAsync(userId, cancellationToken);
        var (startDate, startAtUtc, endAtUtc) = ValidateTaskFields(
            request.Title,
            request.Description,
            request.IsAllDay,
            request.StartDate,
            request.StartAtUtc,
            request.EndAtUtc,
            request.Status,
            request.Priority,
            request.ColorHex,
            request.Recurrence,
            userTimeZone);

        var task = await _db.Tasks
            .Include(t => t.Category)
            .Include(t => t.RecurrenceRule)
            .Include(t => t.Subtasks.OrderBy(s => s.SortOrder))
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Task was not found.");

        Category? category = null;
        if (request.CategoryId.HasValue)
        {
            category = await EnsureUserCategoryAsync(userId, request.CategoryId.Value, cancellationToken);
        }

        task.Title = request.Title.Trim();
        task.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        task.IsAllDay = request.IsAllDay;
        task.StartDate = startDate;
        task.StartAtUtc = startAtUtc;
        task.EndAtUtc = endAtUtc;
        task.Status = request.Status;
        task.Priority = request.Priority;
        task.CategoryId = category?.Id;
        task.Category = category;
        task.ColorHex = DomainRules.NormalizeHexColor(request.ColorHex);
        task.UpdatedAtUtc = _timeProvider.GetUtcNow();

        if (request.Recurrence is null)
        {
            if (task.RecurrenceRule is not null)
            {
                _db.RecurrenceRules.Remove(task.RecurrenceRule);
                task.RecurrenceRule = null;
            }
        }
        else if (task.RecurrenceRule is null)
        {
            var newRule = BuildRecurrenceRule(task.Id, request.Recurrence, startDate);
            _db.RecurrenceRules.Add(newRule);
            task.RecurrenceRule = newRule;
        }
        else
        {
            ApplyRecurrenceRule(task.RecurrenceRule, request.Recurrence, startDate);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return Map(task);
    }

    public async Task<TaskItemResponse> UpdateStatusAsync(
        Guid userId,
        Guid taskId,
        UpdateTaskStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Status))
        {
            throw new ValidationAppException("Invalid task status.");
        }

        var task = await _db.Tasks
            .Include(t => t.Category)
            .Include(t => t.RecurrenceRule)
            .Include(t => t.Subtasks.OrderBy(s => s.SortOrder))
            .Include(t => t.OccurrenceOverrides)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Task was not found.");

        var nowUtc = _timeProvider.GetUtcNow();

        if (request.OccurrenceDate.HasValue && task.RecurrenceRule is not null)
        {
            var occDate = request.OccurrenceDate.Value;
            var existingOverride = task.OccurrenceOverrides.FirstOrDefault(o => o.OccurrenceDate == occDate);
            if (existingOverride is null)
            {
                var userTimeZone = await GetUserTimeZoneAsync(userId, cancellationToken);
                if (!RecurrenceExpander.OccursOnDate(task, occDate, userTimeZone))
                {
                    throw new ValidationAppException($"Date '{occDate:yyyy-MM-dd}' is not a valid occurrence of this recurring task.");
                }

                _db.TaskOccurrenceOverrides.Add(new TaskOccurrenceOverride
                {
                    TaskItemId = task.Id,
                    OccurrenceDate = occDate,
                    Status = request.Status,
                    UpdatedAtUtc = nowUtc
                });
            }
            else
            {
                existingOverride.Status = request.Status;
                existingOverride.UpdatedAtUtc = nowUtc;
            }

            await _db.SaveChangesAsync(cancellationToken);
            return Map(task);
        }

        task.Status = request.Status;
        task.UpdatedAtUtc = nowUtc;
        await _db.SaveChangesAsync(cancellationToken);

        return Map(task);
    }

    public async Task<OccurrenceOverrideResponse> UpsertOccurrenceOverrideAsync(
        Guid userId,
        Guid taskId,
        DateOnly occurrenceDate,
        UpsertOccurrenceOverrideRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Status.HasValue && !Enum.IsDefined(request.Status.Value))
        {
            throw new ValidationAppException("Invalid task status.");
        }

        var task = await _db.Tasks
            .Include(t => t.RecurrenceRule)
            .Include(t => t.OccurrenceOverrides)
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Task was not found.");

        if (task.RecurrenceRule is null)
        {
            throw new ValidationAppException("Occurrence overrides are only supported for recurring tasks.");
        }

        var userTimeZone = await GetUserTimeZoneAsync(userId, cancellationToken);
        var existingOverride = task.OccurrenceOverrides.FirstOrDefault(o => o.OccurrenceDate == occurrenceDate);
        if (existingOverride is null && !RecurrenceExpander.OccursOnDate(task, occurrenceDate, userTimeZone))
        {
            throw new ValidationAppException($"Date '{occurrenceDate:yyyy-MM-dd}' is not a valid occurrence of this recurring task.");
        }

        DateOnly? resolvedDate = request.RescheduledStartDate;
        DateTimeOffset? resolvedStartUtc = null;
        DateTimeOffset? resolvedEndUtc = null;

        if (!request.IsSkipped && (request.RescheduledStartDate.HasValue || request.RescheduledStartAtUtc.HasValue || request.RescheduledEndAtUtc.HasValue))
        {
            if (task.IsAllDay)
            {
                if (!request.RescheduledStartDate.HasValue)
                {
                    throw new ValidationAppException("RescheduledStartDate is required for all-day recurring occurrences.");
                }

                if (request.RescheduledStartAtUtc.HasValue || request.RescheduledEndAtUtc.HasValue)
                {
                    throw new ValidationAppException("All-day recurring occurrences must not specify RescheduledStartAtUtc or RescheduledEndAtUtc.");
                }

                resolvedDate = request.RescheduledStartDate.Value;
            }
            else
            {
                if (!request.RescheduledStartAtUtc.HasValue || !request.RescheduledEndAtUtc.HasValue)
                {
                    throw new ValidationAppException("RescheduledStartAtUtc and RescheduledEndAtUtc are required for timed recurring occurrences.");
                }

                resolvedStartUtc = request.RescheduledStartAtUtc.Value.ToUniversalTime();
                resolvedEndUtc = request.RescheduledEndAtUtc.Value.ToUniversalTime();
                if (resolvedEndUtc <= resolvedStartUtc)
                {
                    throw new ValidationAppException("RescheduledEndAtUtc must be strictly later than RescheduledStartAtUtc.");
                }

                resolvedDate = DomainRules.ToLocalDate(resolvedStartUtc.Value, userTimeZone);
            }
        }

        var nowUtc = _timeProvider.GetUtcNow();
        if (existingOverride is null)
        {
            existingOverride = new TaskOccurrenceOverride
            {
                TaskItemId = task.Id,
                OccurrenceDate = occurrenceDate
            };
            _db.TaskOccurrenceOverrides.Add(existingOverride);
        }

        existingOverride.Status = request.Status ?? existingOverride.Status;
        existingOverride.IsSkipped = request.IsSkipped;
        existingOverride.RescheduledStartDate = request.IsSkipped ? null : resolvedDate;
        existingOverride.RescheduledStartAtUtc = request.IsSkipped ? null : resolvedStartUtc;
        existingOverride.RescheduledEndAtUtc = request.IsSkipped ? null : resolvedEndUtc;
        existingOverride.UpdatedAtUtc = nowUtc;

        await _db.SaveChangesAsync(cancellationToken);

        return new OccurrenceOverrideResponse(
            existingOverride.Id,
            existingOverride.TaskItemId,
            existingOverride.OccurrenceDate,
            existingOverride.Status,
            existingOverride.IsSkipped,
            existingOverride.RescheduledStartDate,
            existingOverride.RescheduledStartAtUtc,
            existingOverride.RescheduledEndAtUtc,
            existingOverride.UpdatedAtUtc);
    }

    public async Task DeleteOccurrenceOverrideAsync(
        Guid userId,
        Guid taskId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken = default)
    {
        var taskExists = await _db.Tasks.AnyAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken);
        if (!taskExists)
        {
            throw new NotFoundAppException("Task was not found.");
        }

        var existingOverride = await _db.TaskOccurrenceOverrides
            .FirstOrDefaultAsync(o => o.TaskItemId == taskId && o.OccurrenceDate == occurrenceDate, cancellationToken)
            ?? throw new NotFoundAppException("Occurrence override was not found.");

        _db.TaskOccurrenceOverrides.Remove(existingOverride);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default)
    {
        var task = await _db.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Task was not found.");

        var nowUtc = _timeProvider.GetUtcNow();
        task.IsDeleted = true;
        task.DeletedAtUtc = nowUtc;
        task.UpdatedAtUtc = nowUtc;

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<TaskItemResponse> RestoreAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default)
    {
        var task = await _db.Tasks
            .IgnoreQueryFilters()
            .Include(t => t.Category)
            .Include(t => t.RecurrenceRule)
            .Include(t => t.Subtasks.OrderBy(s => s.SortOrder))
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Task was not found.");

        if (!task.IsDeleted)
        {
            throw new ConflictAppException("Task is not deleted.");
        }

        task.IsDeleted = false;
        task.DeletedAtUtc = null;
        task.UpdatedAtUtc = _timeProvider.GetUtcNow();

        await _db.SaveChangesAsync(cancellationToken);
        return Map(task);
    }

    public async Task PermanentDeleteAsync(Guid userId, Guid taskId, CancellationToken cancellationToken = default)
    {
        var task = await _db.Tasks
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Task was not found.");

        if (!task.IsDeleted)
        {
            throw new ConflictAppException("Only tasks in trash can be permanently deleted.");
        }

        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<TrashPurgeResponse> PurgeTrashAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var deletedTasks = await _db.Tasks
            .IgnoreQueryFilters()
            .Where(t => t.UserId == userId && t.IsDeleted)
            .ToListAsync(cancellationToken);

        if (deletedTasks.Count == 0)
        {
            return new TrashPurgeResponse(0);
        }

        _db.Tasks.RemoveRange(deletedTasks);
        await _db.SaveChangesAsync(cancellationToken);
        return new TrashPurgeResponse(deletedTasks.Count);
    }

    public async Task<BulkOperationResponse> BulkUpdateStatusAsync(
        Guid userId,
        BulkTaskStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = ValidateBulkIds(request.TaskIds);
        if (!Enum.IsDefined(request.Status))
        {
            throw new ValidationAppException("Invalid task status.");
        }

        var tasks = await _db.Tasks
            .Where(t => t.UserId == userId && ids.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var nowUtc = _timeProvider.GetUtcNow();
        foreach (var task in tasks)
        {
            task.Status = request.Status;
            task.UpdatedAtUtc = nowUtc;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new BulkOperationResponse(tasks.Count);
    }

    public async Task<BulkOperationResponse> BulkRescheduleAsync(
        Guid userId,
        BulkTaskRescheduleRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = ValidateBulkIds(request.TaskIds);
        if (request.NewStartDate.HasValue == request.DayOffset.HasValue)
        {
            throw new ValidationAppException("Specify exactly one of 'newStartDate' or 'dayOffset'.");
        }

        var userTimeZone = await GetUserTimeZoneAsync(userId, cancellationToken);
        var tasks = await _db.Tasks
            .Where(t => t.UserId == userId && ids.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var nowUtc = _timeProvider.GetUtcNow();
        foreach (var task in tasks)
        {
            var targetDate = request.NewStartDate ?? task.StartDate.AddDays(request.DayOffset!.Value);
            if (task.IsAllDay || !task.StartAtUtc.HasValue || !task.EndAtUtc.HasValue)
            {
                task.StartDate = targetDate;
            }
            else
            {
                var localStart = TimeZoneInfo.ConvertTime(task.StartAtUtc.Value, userTimeZone);
                var localTime = TimeOnly.FromDateTime(localStart.DateTime);
                var duration = task.EndAtUtc.Value - task.StartAtUtc.Value;

                var newLocal = targetDate.ToDateTime(localTime, DateTimeKind.Unspecified);
                var newStartUtc = DomainRules.ConvertUnspecifiedLocalToUtc(newLocal, userTimeZone);
                task.StartDate = targetDate;
                task.StartAtUtc = newStartUtc;
                task.EndAtUtc = newStartUtc.Add(duration);
            }

            task.UpdatedAtUtc = nowUtc;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new BulkOperationResponse(tasks.Count);
    }

    public async Task<BulkOperationResponse> BulkDeleteAsync(
        Guid userId,
        BulkTaskDeleteRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = ValidateBulkIds(request.TaskIds);
        var tasks = await _db.Tasks
            .Where(t => t.UserId == userId && ids.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var nowUtc = _timeProvider.GetUtcNow();
        foreach (var task in tasks)
        {
            task.IsDeleted = true;
            task.DeletedAtUtc = nowUtc;
            task.UpdatedAtUtc = nowUtc;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new BulkOperationResponse(tasks.Count);
    }

    private static HashSet<Guid> ValidateBulkIds(IReadOnlyList<Guid>? taskIds)
    {
        if (taskIds is null || taskIds.Count == 0)
        {
            throw new ValidationAppException("At least one taskId is required.");
        }

        if (taskIds.Count > 200)
        {
            throw new ValidationAppException("Cannot process more than 200 tasks in a single bulk request.");
        }

        return taskIds.ToHashSet();
    }

    internal static TaskItemResponse Map(TaskItem task)
    {
        var category = task.Category is null
            ? null
            : new TaskCategorySummary(task.Category.Id, task.Category.Name, task.Category.ColorHex);

        var recurrence = task.RecurrenceRule is null
            ? null
            : new RecurrenceRuleResponse(
                task.RecurrenceRule.Frequency,
                task.RecurrenceRule.Interval,
                DomainRules.MaskToDaysOfWeek(task.RecurrenceRule.DaysOfWeekMask),
                task.RecurrenceRule.EndDate,
                task.RecurrenceRule.MaxOccurrences);

        var subtasks = task.Subtasks
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.CreatedAtUtc)
            .Select(s => new SubtaskResponse(s.Id, s.Title, s.IsCompleted, s.SortOrder, s.CreatedAtUtc, s.UpdatedAtUtc))
            .ToList();

        return new TaskItemResponse(
            task.Id,
            task.Title,
            task.Description,
            task.IsAllDay,
            task.StartDate,
            task.StartAtUtc,
            task.EndAtUtc,
            task.Status,
            task.Priority,
            category,
            task.ColorHex,
            task.ColorHex ?? task.Category?.ColorHex,
            recurrence,
            subtasks,
            task.IsDeleted,
            task.DeletedAtUtc,
            task.CreatedAtUtc,
            task.UpdatedAtUtc);
    }

    private async Task<TimeZoneInfo> GetUserTimeZoneAsync(Guid userId, CancellationToken cancellationToken)
    {
        var timeZoneId = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundAppException("User was not found.");

        return DomainRules.TryResolveTimeZone(timeZoneId, out var tz) ? tz : TimeZoneInfo.Utc;
    }

    private async Task<Category> EnsureUserCategoryAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken)
    {
        return await _db.Categories
            .FirstOrDefaultAsync(c => c.Id == categoryId && c.UserId == userId, cancellationToken)
            ?? throw new ValidationAppException("Specified category does not exist.");
    }

    private static (DateOnly StartDate, DateTimeOffset? StartAtUtc, DateTimeOffset? EndAtUtc) ValidateTaskFields(
        string? title,
        string? description,
        bool isAllDay,
        DateOnly? startDate,
        DateTimeOffset? startAtUtc,
        DateTimeOffset? endAtUtc,
        TaskItemStatus status,
        TaskPriority priority,
        string? colorHex,
        RecurrenceRuleRequest? recurrence,
        TimeZoneInfo userTimeZone)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200)
        {
            throw new ValidationAppException("Task title must be between 1 and 200 characters.");
        }

        if (description is not null && description.Length > 4000)
        {
            throw new ValidationAppException("Task description cannot exceed 4000 characters.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ValidationAppException("Invalid task status.");
        }

        if (!Enum.IsDefined(priority))
        {
            throw new ValidationAppException("Invalid task priority.");
        }

        if (colorHex is not null && !DomainRules.IsValidHexColor(colorHex))
        {
            throw new ValidationAppException("Task color must be a valid hex value like #10B981.");
        }

        DateOnly resolvedStartDate;
        DateTimeOffset? resolvedStartUtc = null;
        DateTimeOffset? resolvedEndUtc = null;

        if (isAllDay)
        {
            if (!startDate.HasValue)
            {
                throw new ValidationAppException("StartDate is required for all-day tasks.");
            }

            if (startAtUtc.HasValue || endAtUtc.HasValue)
            {
                throw new ValidationAppException("All-day tasks must not specify StartAtUtc or EndAtUtc.");
            }

            resolvedStartDate = startDate.Value;
        }
        else
        {
            if (!startAtUtc.HasValue || !endAtUtc.HasValue)
            {
                throw new ValidationAppException("StartAtUtc and EndAtUtc are required for timed tasks.");
            }

            resolvedStartUtc = startAtUtc.Value.ToUniversalTime();
            resolvedEndUtc = endAtUtc.Value.ToUniversalTime();

            if (resolvedEndUtc <= resolvedStartUtc)
            {
                throw new ValidationAppException("EndAtUtc must be strictly later than StartAtUtc.");
            }

            resolvedStartDate = DomainRules.ToLocalDate(resolvedStartUtc.Value, userTimeZone);
        }

        if (recurrence is not null)
        {
            ValidateRecurrence(recurrence, resolvedStartDate);
        }

        return (resolvedStartDate, resolvedStartUtc, resolvedEndUtc);
    }

    private static void ValidateRecurrence(RecurrenceRuleRequest rule, DateOnly startDate)
    {
        if (!Enum.IsDefined(rule.Frequency))
        {
            throw new ValidationAppException("Invalid recurrence frequency.");
        }

        if (rule.Interval < 1 || rule.Interval > 365)
        {
            throw new ValidationAppException("Recurrence interval must be between 1 and 365.");
        }

        if (rule.EndDate.HasValue && rule.EndDate.Value < startDate)
        {
            throw new ValidationAppException("Recurrence endDate cannot be earlier than task startDate.");
        }

        if (rule.MaxOccurrences.HasValue && rule.MaxOccurrences.Value < 1)
        {
            throw new ValidationAppException("Recurrence maxOccurrences must be at least 1.");
        }
    }

    private static RecurrenceRule BuildRecurrenceRule(Guid taskItemId, RecurrenceRuleRequest request, DateOnly startDate)
    {
        var rule = new RecurrenceRule { TaskItemId = taskItemId };
        ApplyRecurrenceRule(rule, request, startDate);
        return rule;
    }

    private static void ApplyRecurrenceRule(RecurrenceRule rule, RecurrenceRuleRequest request, DateOnly startDate)
    {
        rule.Frequency = request.Frequency;
        rule.Interval = request.Interval;
        rule.DaysOfWeekMask = request.Frequency == RecurrenceFrequency.Weekly
            ? DomainRules.DaysOfWeekToMask(request.DaysOfWeek) is var mask && mask != 0
                ? mask
                : 1 << (int)startDate.DayOfWeek
            : 0;
        rule.EndDate = request.EndDate;
        rule.MaxOccurrences = request.MaxOccurrences;
    }
}
