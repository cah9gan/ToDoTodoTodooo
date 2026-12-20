using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Exceptions;
using TimeManager.Services.Contracts;

namespace TimeManager.Services.Services;

public interface ISubtaskService
{
    Task<SubtaskResponse> CreateAsync(Guid userId, Guid taskId, CreateSubtaskRequest request, CancellationToken cancellationToken = default);
    Task<SubtaskResponse> UpdateAsync(Guid userId, Guid taskId, Guid subtaskId, UpdateSubtaskRequest request, CancellationToken cancellationToken = default);
    Task<SubtaskResponse> ToggleAsync(Guid userId, Guid taskId, Guid subtaskId, CancellationToken cancellationToken = default);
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

        var subtask = await FindOwnedSubtaskAsync(userId, taskId, subtaskId, cancellationToken);
        subtask.Title = request.Title.Trim();
        subtask.IsCompleted = request.IsCompleted;
        subtask.SortOrder = request.SortOrder;
        subtask.UpdatedAtUtc = _timeProvider.GetUtcNow();

        await _db.SaveChangesAsync(cancellationToken);
        return Map(subtask);
    }

    public async Task<SubtaskResponse> ToggleAsync(
        Guid userId,
        Guid taskId,
        Guid subtaskId,
        CancellationToken cancellationToken = default)
    {
        var subtask = await FindOwnedSubtaskAsync(userId, taskId, subtaskId, cancellationToken);
        subtask.IsCompleted = !subtask.IsCompleted;
        subtask.UpdatedAtUtc = _timeProvider.GetUtcNow();

        await _db.SaveChangesAsync(cancellationToken);
        return Map(subtask);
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

    private static void ValidateTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200)
        {
            throw new ValidationAppException("Subtask title must be between 1 and 200 characters.");
        }
    }

    private static SubtaskResponse Map(SubtaskItem s) => new(
        s.Id,
        s.Title,
        s.IsCompleted,
        s.SortOrder,
        s.CreatedAtUtc,
        s.UpdatedAtUtc);
}
