using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Domain.Enums;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Интерактивный календарь: выборка задач и развёрнутых повторений за период.
/// </summary>
[ApiController]
[Route("api/calendar")]
[Authorize]
[Produces("application/json")]
public sealed class CalendarController : ControllerBase
{
    private readonly ICalendarService _calendarService;

    public CalendarController(ICalendarService calendarService)
    {
        _calendarService = calendarService;
    }

    /// <summary>Получить задачи и экземпляры повторяющихся задач за период [from, to].</summary>
    [HttpGet]
    [ProducesResponseType(typeof(CalendarRangeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CalendarRangeResponse>> GetRange(
        [FromQuery] DateOnly from,
        [FromQuery] DateOnly to,
        [FromQuery] TaskItemStatus? status,
        [FromQuery] TaskPriority? priority,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        CancellationToken cancellationToken = default)
    {
        var filter = new CalendarFilterQuery(status, priority, categoryId, search);
        return Ok(await _calendarService.GetRangeAsync(User.GetUserId(), from, to, filter, cancellationToken));
    }
}
