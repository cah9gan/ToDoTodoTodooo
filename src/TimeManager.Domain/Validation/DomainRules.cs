using System.Text.RegularExpressions;

namespace TimeManager.Domain.Validation;

public static partial class DomainRules
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SimpleEmailRegex();

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && email.Trim().Length <= 320 && SimpleEmailRegex().IsMatch(email.Trim());

    public static bool IsValidHexColor(string? colorHex) =>
        !string.IsNullOrWhiteSpace(colorHex) && HexColorRegex().IsMatch(colorHex.Trim());

    public static string? NormalizeHexColor(string? colorHex) =>
        string.IsNullOrWhiteSpace(colorHex) ? null : colorHex.Trim().ToUpperInvariant();

    public static bool TryResolveTimeZone(string? timeZoneId, out TimeZoneInfo timeZone)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            timeZone = TimeZoneInfo.Utc;
            return false;
        }

        return TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out timeZone!);
    }

    public static DateOnly ToLocalDate(DateTimeOffset utcTime, TimeZoneInfo timeZone)
    {
        var local = TimeZoneInfo.ConvertTime(utcTime, timeZone);
        return DateOnly.FromDateTime(local.DateTime);
    }

    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetLocalDayBoundsUtc(
        DateOnly localDate,
        TimeZoneInfo timeZone)
    {
        var startLocal = localDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var nextLocal = localDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

        var startUtc = ConvertUnspecifiedLocalToUtc(startLocal, timeZone);
        var endUtc = ConvertUnspecifiedLocalToUtc(nextLocal, timeZone);
        return (startUtc, endUtc);
    }

    /// <summary>
    /// Переводит локальное время без смещения в UTC, безопасно обрабатывая переходы DST.
    /// </summary>
    public static DateTimeOffset ConvertUnspecifiedLocalToUtc(DateTime localUnspecified, TimeZoneInfo timeZone)
    {
        var unspecified = DateTime.SpecifyKind(localUnspecified, DateTimeKind.Unspecified);

        if (timeZone.IsInvalidTime(unspecified))
        {
            // При пропущенном часе (spring-forward) сдвигаем вперёд до первого валидного времени.
            var candidate = unspecified;
            while (timeZone.IsInvalidTime(candidate))
            {
                candidate = candidate.AddMinutes(1);
            }

            var adjustedUtc = TimeZoneInfo.ConvertTimeToUtc(candidate, timeZone);
            return new DateTimeOffset(adjustedUtc, TimeSpan.Zero);
        }

        if (timeZone.IsAmbiguousTime(unspecified))
        {
            // При повторённом часе (fall-back) берём более раннее смещение (до перевода стрелок).
            var offsets = timeZone.GetAmbiguousTimeOffsets(unspecified);
            var earlierOffset = offsets.Max();
            return new DateTimeOffset(unspecified, earlierOffset).ToUniversalTime();
        }

        var utc = TimeZoneInfo.ConvertTimeToUtc(unspecified, timeZone);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }

    public static int DaysOfWeekToMask(IEnumerable<DayOfWeek>? days)
    {
        if (days is null)
        {
            return 0;
        }

        var mask = 0;
        foreach (var day in days)
        {
            mask |= 1 << (int)day;
        }

        return mask;
    }

    public static IReadOnlyList<DayOfWeek> MaskToDaysOfWeek(int mask)
    {
        var result = new List<DayOfWeek>();
        for (var i = 0; i < 7; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                result.Add((DayOfWeek)i);
            }
        }

        return result;
    }
}
