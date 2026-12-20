using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Подзадачи (чек-лист) внутри задачи.
/// </summary>
[ApiController]
[Route("api/tasks/{taskId:guid}/subtasks")]
[Authorize]
[Produces("application/json")]
public sealed class SubtasksController : ControllerBase
{
    private readonly ISubtaskService _subtaskService;

    public SubtasksController(ISubtaskService subtaskService)
    {
        _subtaskService = subtaskService;
    }

    /// <summary>Добавить подзадачу.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(SubtaskResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubtaskResponse>> Create(Guid taskId, CreateSubtaskRequest request, CancellationToken cancellationToken)
    {
        var created = await _subtaskService.CreateAsync(User.GetUserId(), taskId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Обновить подзадачу.</summary>
    [HttpPut("{subtaskId:guid}")]
    [ProducesResponseType(typeof(SubtaskResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubtaskResponse>> Update(Guid taskId, Guid subtaskId, UpdateSubtaskRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _subtaskService.UpdateAsync(User.GetUserId(), taskId, subtaskId, request, cancellationToken));
    }

    /// <summary>Переключить отметку выполнения подзадачи (для повторяющейся — можно передать occurrenceDate).</summary>
    [HttpPatch("{subtaskId:guid}/toggle")]
    [ProducesResponseType(typeof(SubtaskResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubtaskResponse>> Toggle(
        Guid taskId,
        Guid subtaskId,
        [FromQuery] DateOnly? occurrenceDate = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _subtaskService.ToggleAsync(User.GetUserId(), taskId, subtaskId, occurrenceDate, cancellationToken));
    }

    /// <summary>Массово обновить порядок сортировки подзадач.</summary>
    [HttpPut("reorder")]
    [ProducesResponseType(typeof(IReadOnlyList<SubtaskResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SubtaskResponse>>> Reorder(
        Guid taskId,
        ReorderSubtasksRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _subtaskService.ReorderAsync(User.GetUserId(), taskId, request, cancellationToken));
    }

    /// <summary>Удалить подзадачу.</summary>
    [HttpDelete("{subtaskId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid taskId, Guid subtaskId, CancellationToken cancellationToken)
    {
        await _subtaskService.DeleteAsync(User.GetUserId(), taskId, subtaskId, cancellationToken);
        return NoContent();
    }
}
