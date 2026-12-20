using System.Text;
using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Enums;
using TimeManager.Domain.Exceptions;
using TimeManager.Domain.Validation;
using TimeManager.Services.Contracts;
using TimeManager.Services.Security;

namespace TimeManager.Services.Services;

public interface IExportService
{
    Task<JsonBackupResponse> ExportJsonAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<string> ExportIcsAsync(Guid userId, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default);
    Task<CalendarFeedTokenResponse> GenerateOrRotateFeedTokenAsync(Guid userId, string baseUrl, CancellationToken cancellationToken = default);
    Task RevokeFeedTokenAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<string> ExportIcsByFeedTokenAsync(string rawToken, CancellationToken cancellationToken = default);
}

public sealed class ExportService : IExportService
{
    private readonly AppDbContext _db;
    private readonly ICalendarService _calendarService;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _timeProvider;

    public ExportService(
        AppDbContext db,
        ICalendarService calendarService,
        ITokenService tokenService,
        TimeProvider timeProvider)
    {
        _db = db;
        _calendarService = calendarService;
        _tokenService = tokenService;
        _timeProvider = timeProvider;
    }

    public async Task<JsonBackupResponse> ExportJsonAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User was not found.");

        var categories = await _db.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.Name)
            .Select(c => new BackupCategory(c.Id, c.Name, c.ColorHex, c.CreatedAtUtc, c.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        var tasks = await _db.Tasks
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(t => t.RecurrenceRule)
            .Include(t => t.OccurrenceOverrides)
            .Include(t => t.Reminders)
            .Include(t => t.Subtasks)
                .ThenInclude(s => s.OccurrenceOverrides)
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var backupTasks = tasks.Select(t => new BackupTask(
            t.Id,
            t.Title,
            t.Description,
            t.IsAllDay,
            t.StartDate,
            t.StartAtUtc,
            t.EndAtUtc,
            t.Status,
            t.Priority,
            t.CategoryId,
            t.ColorHex,
            t.IsDeleted,
            t.DeletedAtUtc,
            t.RecurrenceRule is null
                ? null
                : new RecurrenceRuleResponse(
                    t.RecurrenceRule.Frequency,
                    t.RecurrenceRule.Interval,
                    DomainRules.MaskToDaysOfWeek(t.RecurrenceRule.DaysOfWeekMask),
                    t.RecurrenceRule.EndDate,
                    t.RecurrenceRule.MaxOccurrences),
            t.Subtasks
                .OrderBy(s => s.SortOrder)
                .Select(s => new BackupSubtask(
                    s.Id,
                    s.Title,
                    s.IsCompleted,
                    s.SortOrder,
                    s.OccurrenceOverrides
                        .OrderBy(o => o.OccurrenceDate)
                        .Select(o => new BackupSubtaskOverride(o.OccurrenceDate, o.IsCompleted, o.UpdatedAtUtc))
                        .ToList()))
                .ToList(),
            t.OccurrenceOverrides
                .OrderBy(o => o.OccurrenceDate)
                .Select(o => new BackupOccurrenceOverride(
                    o.OccurrenceDate,
                    o.Status,
                    o.IsSkipped,
                    o.RescheduledStartDate,
                    o.RescheduledStartAtUtc,
                    o.RescheduledEndAtUtc,
                    o.UpdatedAtUtc))
                .ToList(),
            t.Reminders
                .OrderBy(r => r.Channel)
                .ThenBy(r => r.OffsetMinutesBefore)
                .Select(r => new BackupReminder(r.Id, r.Channel, r.OffsetMinutesBefore, r.LocalTimeOfDay, r.IsEnabled))
                .ToList(),
            t.CreatedAtUtc,
            t.UpdatedAtUtc)).ToList();

        return new JsonBackupResponse(
            SchemaVersion: 2,
            ExportedAtUtc: _timeProvider.GetUtcNow(),
            Profile: new BackupProfile(user.Id, user.Email, user.DisplayName, user.TimeZoneId, user.IsEmailConfirmed, user.CreatedAtUtc),
            Categories: categories,
            Tasks: backupTasks);
    }

    public async Task<string> ExportIcsAsync(
        Guid userId,
        DateOnly? from = null,
        DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Select(u => new { u.Id, u.TimeZoneId, u.DisplayName })
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User was not found.");

        var tz = DomainRules.TryResolveTimeZone(user.TimeZoneId, out var resolved) ? resolved : TimeZoneInfo.Utc;
        var todayLocal = DomainRules.ToLocalDate(_timeProvider.GetUtcNow(), tz);

        var resolvedFrom = from ?? todayLocal.AddDays(-30);
        var resolvedTo = to ?? todayLocal.AddDays(335);

        if (resolvedTo < resolvedFrom)
        {
            throw new ValidationAppException("'to' date must be greater than or equal to 'from' date.");
        }

        if (resolvedTo.DayNumber - resolvedFrom.DayNumber > 366)
        {
            throw new ValidationAppException("ICS export range cannot exceed 366 days.");
        }

        var calendar = await _calendarService.GetRangeAsync(userId, resolvedFrom, resolvedTo, new CalendarFilterQuery(), cancellationToken);
        return BuildIcsDocument(calendar.Items, user.DisplayName, _timeProvider.GetUtcNow());
    }

    public async Task<CalendarFeedTokenResponse> GenerateOrRotateFeedTokenAsync(
        Guid userId,
        string baseUrl,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User was not found.");

        var nowUtc = _timeProvider.GetUtcNow();
        var rawToken = _tokenService.GenerateOpaqueToken();
        user.CalendarFeedTokenHash = _tokenService.ComputeSha256Hex(rawToken);
        user.CalendarFeedTokenCreatedAtUtc = nowUtc;
        user.UpdatedAtUtc = nowUtc;

        await _db.SaveChangesAsync(cancellationToken);

        var cleanBase = baseUrl.TrimEnd('/');
        var feedUrl = $"{cleanBase}/api/calendar/feed/{Uri.EscapeDataString(rawToken)}.ics";
        var webcalUrl = feedUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? $"webcal://{feedUrl["https://".Length..]}"
            : feedUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                ? $"webcal://{feedUrl["http://".Length..]}"
                : feedUrl;

        return new CalendarFeedTokenResponse(rawToken, feedUrl, webcalUrl, nowUtc);
    }

    public async Task RevokeFeedTokenAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundAppException("User was not found.");

        user.CalendarFeedTokenHash = null;
        user.CalendarFeedTokenCreatedAtUtc = null;
        user.UpdatedAtUtc = _timeProvider.GetUtcNow();

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> ExportIcsByFeedTokenAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new NotFoundAppException("Calendar feed was not found.");
        }

        var hash = _tokenService.ComputeSha256Hex(rawToken.Trim());
        var userId = await _db.Users
            .AsNoTracking()
            .Where(u => u.CalendarFeedTokenHash == hash)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (!userId.HasValue)
        {
            throw new NotFoundAppException("Calendar feed was not found.");
        }

        return await ExportIcsAsync(userId.Value, null, null, cancellationToken);
    }

    public static string BuildIcsDocument(
        IReadOnlyList<CalendarTaskItemResponse> items,
        string calendarOwnerName,
        DateTimeOffset nowUtc)
    {
        var sb = new StringBuilder();
        var dtStamp = nowUtc.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");

        AppendLine(sb, "BEGIN:VCALENDAR");
        AppendLine(sb, "VERSION:2.0");
        AppendLine(sb, "PRODID:-//TimeManager//Calendar v2//EN");
        AppendLine(sb, "CALSCALE:GREGORIAN");
        AppendLine(sb, "METHOD:PUBLISH");
        AppendLine(sb, $"X-WR-CALNAME:{EscapeText($"TimeManager - {calendarOwnerName}")}");

        foreach (var item in items)
        {
            var uidDate = (item.OriginalDate ?? item.OccurrenceDate).ToString("yyyyMMdd");
            AppendLine(sb, "BEGIN:VEVENT");
            AppendLine(sb, $"UID:{item.TaskId:N}-{uidDate}@timemanager.local");
            AppendLine(sb, $"DTSTAMP:{dtStamp}");

            if (item.IsAllDay || !item.StartAtUtc.HasValue || !item.EndAtUtc.HasValue)
            {
                AppendLine(sb, $"DTSTART;VALUE=DATE:{item.OccurrenceDate:yyyyMMdd}");
                AppendLine(sb, $"DTEND;VALUE=DATE:{item.OccurrenceDate.AddDays(1):yyyyMMdd}");
            }
            else
            {
                AppendLine(sb, $"DTSTART:{item.StartAtUtc.Value.ToUniversalTime():yyyyMMdd'T'HHmmss'Z'}");
                AppendLine(sb, $"DTEND:{item.EndAtUtc.Value.ToUniversalTime():yyyyMMdd'T'HHmmss'Z'}");
            }

            AppendLine(sb, $"SUMMARY:{EscapeText(item.Title)}");
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                AppendLine(sb, $"DESCRIPTION:{EscapeText(item.Description)}");
            }

            if (item.Category is not null)
            {
                AppendLine(sb, $"CATEGORIES:{EscapeText(item.Category.Name)}");
            }

            var icsStatus = item.Status switch
            {
                TaskItemStatus.Cancelled => "CANCELLED",
                _ => "CONFIRMED"
            };
            AppendLine(sb, $"STATUS:{icsStatus}");

            var icsPriority = item.Priority switch
            {
                TaskPriority.High => 1,
                TaskPriority.Medium => 5,
                _ => 9
            };
            AppendLine(sb, $"PRIORITY:{icsPriority}");
            AppendLine(sb, "END:VEVENT");
        }

        AppendLine(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    private static void AppendLine(StringBuilder sb, string line)
    {
        sb.Append(line).Append("\r\n");
    }

    private static string EscapeText(string value) =>
        value
            .Replace("\\", "\\\\")
            .Replace("\r\n", "\\n")
            .Replace("\n", "\\n")
            .Replace("\r", "\\n")
            .Replace(";", "\\;")
            .Replace(",", "\\,");
}
