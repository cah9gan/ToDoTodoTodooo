using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Domain.Enums;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Вкладка «Сегодня»: задачи текущего дня и виртуально перенесённые просроченные задачи.
/// </summary>
[ApiController]
[Route("api/today")]
[Authorize]
[Produces("application/json")]
public sealed class TodayController : ControllerBase
{
    private readonly ICalendarService _calendarService;

    public TodayController(ICalendarService calendarService)
    {
        _calendarService = calendarService;
    }

    /// <summary>Получить задачи на текущий день пользователя с учётом часового пояса и автопереноса просроченных.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(TodayResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<TodayResponse>> GetToday(
        [FromQuery] TaskItemStatus? status,
        [FromQuery] TaskPriority? priority,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        CancellationToken cancellationToken = default)
    {
        var filter = new CalendarFilterQuery(status, priority, categoryId, search);
        return Ok(await _calendarService.GetTodayAsync(User.GetUserId(), filter, cancellationToken));
    }
}
