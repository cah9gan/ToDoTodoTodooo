using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Domain.Enums;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Управление задачами, статусами, мягким удалением и корзиной.
/// </summary>
[ApiController]
[Route("api/tasks")]
[Authorize]
[Produces("application/json")]
public sealed class TasksController : ControllerBase
{
    private readonly ITaskService _taskService;

    public TasksController(ITaskService taskService)
    {
        _taskService = taskService;
    }

    /// <summary>Список активных задач с фильтрацией, поиском, сортировкой и пагинацией.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TaskItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TaskItemResponse>>> GetTasks(
        [FromQuery] TaskItemStatus? status,
        [FromQuery] TaskPriority? priority,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] bool? overdueOnly = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDir = null,
        CancellationToken cancellationToken = default)
    {
        var query = new TaskFilterQuery(status, priority, categoryId, search, page, pageSize, from, to, overdueOnly, sortBy, sortDir);
        return Ok(await _taskService.GetTasksAsync(User.GetUserId(), query, cancellationToken));
    }

    /// <summary>Получить мягко удалённые задачи (корзина).</summary>
    [HttpGet("trash")]
    [ProducesResponseType(typeof(IReadOnlyList<TaskItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TaskItemResponse>>> GetTrash(CancellationToken cancellationToken)
    {
        return Ok(await _taskService.GetTrashAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>Полностью очистить корзину (окончательно удалить все мягко удалённые задачи).</summary>
    [HttpDelete("trash")]
    [ProducesResponseType(typeof(TrashPurgeResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<TrashPurgeResponse>> PurgeTrash(CancellationToken cancellationToken)
    {
        return Ok(await _taskService.PurgeTrashAsync(User.GetUserId(), cancellationToken));
    }

    /// <summary>Массовая смена статуса для выбранных задач.</summary>
    [HttpPost("bulk/status")]
    [ProducesResponseType(typeof(BulkOperationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkOperationResponse>> BulkUpdateStatus(
        BulkTaskStatusRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _taskService.BulkUpdateStatusAsync(User.GetUserId(), request, cancellationToken));
    }

    /// <summary>Массовый перенос даты для выбранных задач (указать newStartDate или dayOffset).</summary>
    [HttpPost("bulk/reschedule")]
    [ProducesResponseType(typeof(BulkOperationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkOperationResponse>> BulkReschedule(
        BulkTaskRescheduleRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _taskService.BulkRescheduleAsync(User.GetUserId(), request, cancellationToken));
    }

    /// <summary>Массовое мягкое удаление выбранных задач в корзину.</summary>
    [HttpPost("bulk/delete")]
    [ProducesResponseType(typeof(BulkOperationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkOperationResponse>> BulkDelete(
        BulkTaskDeleteRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _taskService.BulkDeleteAsync(User.GetUserId(), request, cancellationToken));
    }

    /// <summary>Получить задачу по ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TaskItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskItemResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _taskService.GetByIdAsync(User.GetUserId(), id, cancellationToken));
    }

    /// <summary>Создать задачу (на весь день или со временем, с опциональными повторением и подзадачами).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(TaskItemResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TaskItemResponse>> Create(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        var created = await _taskService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Полное обновление задачи (для повторяющейся задачи обновляет правило всей серии).</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(TaskItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskItemResponse>> Update(Guid id, UpdateTaskRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _taskService.UpdateAsync(User.GetUserId(), id, request, cancellationToken));
    }

    /// <summary>Изменить статус задачи (для повторяющейся — можно передать occurrenceDate для конкретной даты).</summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(TaskItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskItemResponse>> UpdateStatus(Guid id, UpdateTaskStatusRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _taskService.UpdateStatusAsync(User.GetUserId(), id, request, cancellationToken));
    }

    /// <summary>Переопределить один экземпляр повторяющейся задачи (статус, пропуск или разовый перенос даты/времени без изменения всей серии).</summary>
    [HttpPut("{id:guid}/occurrences/{date}")]
    [ProducesResponseType(typeof(OccurrenceOverrideResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OccurrenceOverrideResponse>> UpsertOccurrenceOverride(
        Guid id,
        DateOnly date,
        UpsertOccurrenceOverrideRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _taskService.UpsertOccurrenceOverrideAsync(User.GetUserId(), id, date, request, cancellationToken));
    }

    /// <summary>Сбросить переопределение одного экземпляра повторяющейся задачи (вернуть к правилу серии).</summary>
    [HttpDelete("{id:guid}/occurrences/{date}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteOccurrenceOverride(
        Guid id,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        await _taskService.DeleteOccurrenceOverrideAsync(User.GetUserId(), id, date, cancellationToken);
        return NoContent();
    }

    /// <summary>Мягкое удаление задачи (перенос в корзину).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _taskService.DeleteAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }

    /// <summary>Восстановить мягко удалённую задачу из корзины.</summary>
    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType(typeof(TaskItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TaskItemResponse>> Restore(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _taskService.RestoreAsync(User.GetUserId(), id, cancellationToken));
    }

    /// <summary>Окончательно удалить задачу из корзины.</summary>
    [HttpDelete("{id:guid}/permanent")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PermanentDelete(Guid id, CancellationToken cancellationToken)
    {
        await _taskService.PermanentDeleteAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }
}
