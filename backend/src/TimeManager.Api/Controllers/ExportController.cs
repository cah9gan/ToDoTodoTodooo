using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TimeManager.Api.Infrastructure;
using TimeManager.Services.Contracts;
using TimeManager.Services.Services;

namespace TimeManager.Api.Controllers;

/// <summary>
/// Экспорт данных пользователя (JSON-бэкап и iCalendar .ics).
/// </summary>
[ApiController]
[Route("api/export")]
[Authorize]
public sealed class ExportController : ControllerBase
{
    private readonly IExportService _exportService;

    public ExportController(IExportService exportService)
    {
        _exportService = exportService;
    }

    /// <summary>Полный JSON-бэкап профиля, категорий, задач, подзадач, повторений и напоминаний (без секретов).</summary>
    [HttpGet("json")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(JsonBackupResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<JsonBackupResponse>> ExportJson(CancellationToken cancellationToken)
    {
        var backup = await _exportService.ExportJsonAsync(User.GetUserId(), cancellationToken);
        return Ok(backup);
    }

    /// <summary>Скачать календарь в формате iCalendar (.ics, RFC 5545).</summary>
    [HttpGet("ics")]
    [Produces("text/calendar")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportIcs(
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var ics = await _exportService.ExportIcsAsync(User.GetUserId(), from, to, cancellationToken);
        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", "timemanager.ics");
    }
}
