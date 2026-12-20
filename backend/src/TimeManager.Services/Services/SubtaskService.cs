using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Exceptions;
using TimeManager.Domain.Validation;
using TimeManager.Services.Contracts;

namespace TimeManager.Services.Services;

public interface ISubtaskService
{
    Task<SubtaskResponse> CreateAsync(Guid userId, Guid taskId, CreateSubtaskRequest request, CancellationToken cancellationToken = default);
    Task<SubtaskResponse> UpdateAsync(Guid userId, Guid taskId, Guid subtaskId, UpdateSubtaskRequest request, CancellationToken cancellationToken = default);
    Task<SubtaskResponse> ToggleAsync(Guid userId, Guid taskId, Guid subtaskId, DateOnly? occurrenceDate = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SubtaskResponse>> ReorderAsync(Guid userId, Guid taskId, ReorderSubtasksRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid taskId, Guid subtaskId, CancellationToken cancellationToken = default);
}

public sealed class SubtaskService : ISubtaskService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;

    public SubtaskService(AppDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<SubtaskResponse> CreateAsync(
        Guid userId,
        Guid taskId,
        CreateSubtaskRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateTitle(request.Title);

        var taskExists = await _db.Tasks.AnyAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken);
        if (!taskExists)
        {
            throw new NotFoundAppException("Task was not found.");
        }

        var nextOrder = request.SortOrder ?? (await _db.Subtasks
            .Where(s => s.TaskItemId == taskId)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync(cancellationToken) ?? -1) + 1;

        var nowUtc = _timeProvider.GetUtcNow();
        var subtask = new SubtaskItem
        {
            TaskItemId = taskId,
            Title = request.Title.Trim(),
            SortOrder = nextOrder,
            IsCompleted = false,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        _db.Subtasks.Add(subtask);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(subtask);
    }

    public async Task<SubtaskResponse> UpdateAsync(
        Guid userId,
        Guid taskId,
        Guid subtaskId,
        UpdateSubtaskRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateTitle(request.Title);

        var subtask = await _db.Subtasks
            .Include(s => s.TaskItem)
                .ThenInclude(t => t.RecurrenceRule)
            .Include(s => s.TaskItem)
                .ThenInclude(t => t.OccurrenceOverrides)
            .Include(s => s.OccurrenceOverrides)
            .FirstOrDefaultAsync(
                s => s.Id == subtaskId && s.TaskItemId == taskId && s.TaskItem.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundAppException("Subtask was not found.");

        var nowUtc = _timeProvider.GetUtcNow();
        subtask.Title = request.Title.Trim();
        subtask.SortOrder = request.SortOrder;
        subtask.UpdatedAtUtc = nowUtc;

        if (request.OccurrenceDate.HasValue && subtask.TaskItem.RecurrenceRule is not null)
        {
            var occDate = request.OccurrenceDate.Value;
            await EnsureValidOccurrenceDateAsync(userId, subtask.TaskItem, occDate, cancellationToken);

            var existing = subtask.OccurrenceOverrides.FirstOrDefault(o => o.OccurrenceDate == occDate);
            if (existing is null)
            {
                _db.SubtaskOccurrenceOverrides.Add(new SubtaskOccurrenceOverride
                {
                    SubtaskItemId = subtask.Id,
                    OccurrenceDate = occDate,
                    IsCompleted = request.IsCompleted,
                    UpdatedAtUtc = nowUtc
                });
            }
            else
            {
                existing.IsCompleted = request.IsCompleted;
                existing.UpdatedAtUtc = nowUtc;
            }

            await _db.SaveChangesAsync(cancellationToken);
            return Map(subtask, request.IsCompleted);
        }

        subtask.IsCompleted = request.IsCompleted;
        await _db.SaveChangesAsync(cancellationToken);
        return Map(subtask);
    }

    public async Task<SubtaskResponse> ToggleAsync(
        Guid userId,
        Guid taskId,
        Guid subtaskId,
        DateOnly? occurrenceDate = null,
        CancellationToken cancellationToken = default)
    {
        var subtask = await _db.Subtasks
            .Include(s => s.TaskItem)
                .ThenInclude(t => t.RecurrenceRule)
            .Include(s => s.TaskItem)
                .ThenInclude(t => t.OccurrenceOverrides)
            .Include(s => s.OccurrenceOverrides)
            .FirstOrDefaultAsync(
                s => s.Id == subtaskId && s.TaskItemId == taskId && s.TaskItem.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundAppException("Subtask was not found.");

        var nowUtc = _timeProvider.GetUtcNow();
        if (occurrenceDate.HasValue && subtask.TaskItem.RecurrenceRule is not null)
        {
            var occDate = occurrenceDate.Value;
            await EnsureValidOccurrenceDateAsync(userId, subtask.TaskItem, occDate, cancellationToken);

            var existing = subtask.OccurrenceOverrides.FirstOrDefault(o => o.OccurrenceDate == occDate);
            bool nextCompleted;
            if (existing is null)
            {
                nextCompleted = !subtask.IsCompleted;
                _db.SubtaskOccurrenceOverrides.Add(new SubtaskOccurrenceOverride
                {
                    SubtaskItemId = subtask.Id,
                    OccurrenceDate = occDate,
                    IsCompleted = nextCompleted,
                    UpdatedAtUtc = nowUtc
                });
            }
            else
            {
                nextCompleted = !existing.IsCompleted;
                existing.IsCompleted = nextCompleted;
                existing.UpdatedAtUtc = nowUtc;
            }

            await _db.SaveChangesAsync(cancellationToken);
            return Map(subtask, nextCompleted);
        }

        subtask.IsCompleted = !subtask.IsCompleted;
        subtask.UpdatedAtUtc = nowUtc;

        await _db.SaveChangesAsync(cancellationToken);
        return Map(subtask);
    }

    public async Task<IReadOnlyList<SubtaskResponse>> ReorderAsync(
        Guid userId,
        Guid taskId,
        ReorderSubtasksRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            throw new ValidationAppException("At least one subtask item is required for reordering.");
        }

        var taskExists = await _db.Tasks.AnyAsync(t => t.Id == taskId && t.UserId == userId, cancellationToken);
        if (!taskExists)
        {
            throw new NotFoundAppException("Task was not found.");
        }

        var subtasks = await _db.Subtasks
            .Where(s => s.TaskItemId == taskId)
            .ToListAsync(cancellationToken);

        var byId = subtasks.ToDictionary(s => s.Id);
        var nowUtc = _timeProvider.GetUtcNow();

        foreach (var item in request.Items)
        {
            if (!byId.TryGetValue(item.SubtaskId, out var subtask))
            {
                throw new ValidationAppException($"Subtask '{item.SubtaskId}' does not belong to this task.");
            }

            subtask.SortOrder = item.SortOrder;
            subtask.UpdatedAtUtc = nowUtc;
        }

        await _db.SaveChangesAsync(cancellationToken);

        return subtasks
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.CreatedAtUtc)
            .Select(s => Map(s))
            .ToList();
    }

    public async Task DeleteAsync(
        Guid userId,
        Guid taskId,
        Guid subtaskId,
        CancellationToken cancellationToken = default)
    {
        var subtask = await FindOwnedSubtaskAsync(userId, taskId, subtaskId, cancellationToken);
        _db.Subtasks.Remove(subtask);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<SubtaskItem> FindOwnedSubtaskAsync(
        Guid userId,
        Guid taskId,
        Guid subtaskId,
        CancellationToken cancellationToken)
    {
        return await _db.Subtasks
            .FirstOrDefaultAsync(
                s => s.Id == subtaskId && s.TaskItemId == taskId && s.TaskItem.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundAppException("Subtask was not found.");
    }

    private async Task EnsureValidOccurrenceDateAsync(
        Guid userId,
        TaskItem task,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken)
    {
        if (task.OccurrenceOverrides.Any(o => o.OccurrenceDate == occurrenceDate))
        {
            return;
        }

        var timeZoneId = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? "UTC";

        var tz = DomainRules.TryResolveTimeZone(timeZoneId, out var resolved) ? resolved : TimeZoneInfo.Utc;
        if (!RecurrenceExpander.OccursOnDate(task, occurrenceDate, tz))
        {
            throw new ValidationAppException($"Date '{occurrenceDate:yyyy-MM-dd}' is not a valid occurrence of this recurring task.");
        }
    }

    private static void ValidateTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200)
        {
            throw new ValidationAppException("Subtask title must be between 1 and 200 characters.");
        }
    }

    private static SubtaskResponse Map(SubtaskItem s, bool? isCompletedOverride = null) => new(
        s.Id,
        s.Title,
        isCompletedOverride ?? s.IsCompleted,
        s.SortOrder,
        s.CreatedAtUtc,
        s.UpdatedAtUtc);
}
