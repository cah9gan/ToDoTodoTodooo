using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Domain.Enums;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Интерактивный календарь: выборка задач, развёрнутые повторения и webcal-подписка.
/// </summary>
[ApiController]
[Route("api/calendar")]
[Authorize]
[Produces("application/json")]
public sealed class CalendarController : ControllerBase
{
    private readonly ICalendarService _calendarService;
    private readonly IExportService _exportService;

    public CalendarController(ICalendarService calendarService, IExportService exportService)
    {
        _calendarService = calendarService;
        _exportService = exportService;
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

    /// <summary>Выпустить или ротировать секретный токен webcal-подписки (.ics).</summary>
    [HttpPost("feed-token")]
    [ProducesResponseType(typeof(CalendarFeedTokenResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<CalendarFeedTokenResponse>> GenerateFeedToken(CancellationToken cancellationToken)
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        return Ok(await _exportService.GenerateOrRotateFeedTokenAsync(User.GetUserId(), baseUrl, cancellationToken));
    }

    /// <summary>Отозвать ссылку подписки на календарь (.ics).</summary>
    [HttpDelete("feed-token")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeFeedToken(CancellationToken cancellationToken)
    {
        await _exportService.RevokeFeedTokenAsync(User.GetUserId(), cancellationToken);
        return NoContent();
    }

    /// <summary>Публичная iCalendar (.ics) подписка по секретному SHA-256-токену.</summary>
    [HttpGet("feed/{token}.ics")]
    [AllowAnonymous]
    [Produces("text/calendar")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFeed(string token, CancellationToken cancellationToken)
    {
        var ics = await _exportService.ExportIcsByFeedTokenAsync(token, cancellationToken);
        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", "timemanager.ics");
    }
}
