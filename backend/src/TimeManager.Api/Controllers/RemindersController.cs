using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Напоминания для задачи (Email и Web Push).
/// </summary>
[ApiController]
[Route("api/tasks/{taskId:guid}/reminders")]
[Authorize]
[Produces("application/json")]
public sealed class RemindersController : ControllerBase
{
    private readonly IReminderService _reminderService;

    public RemindersController(IReminderService reminderService)
    {
        _reminderService = reminderService;
    }

    /// <summary>Список напоминаний задачи.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ReminderResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ReminderResponse>>> GetByTask(Guid taskId, CancellationToken cancellationToken)
    {
        return Ok(await _reminderService.GetByTaskAsync(User.GetUserId(), taskId, cancellationToken));
    }

    /// <summary>Добавить напоминание к задаче.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ReminderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReminderResponse>> Create(
        Guid taskId,
        CreateReminderRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _reminderService.CreateAsync(User.GetUserId(), taskId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Обновить напоминание задачи.</summary>
    [HttpPut("{reminderId:guid}")]
    [ProducesResponseType(typeof(ReminderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReminderResponse>> Update(
        Guid taskId,
        Guid reminderId,
        UpdateReminderRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _reminderService.UpdateAsync(User.GetUserId(), taskId, reminderId, request, cancellationToken));
    }

    /// <summary>Удалить напоминание задачи.</summary>
    [HttpDelete("{reminderId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid taskId, Guid reminderId, CancellationToken cancellationToken)
    {
        await _reminderService.DeleteAsync(User.GetUserId(), taskId, reminderId, cancellationToken);
        return NoContent();
    }
}
