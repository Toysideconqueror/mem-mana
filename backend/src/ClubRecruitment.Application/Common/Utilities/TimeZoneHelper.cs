namespace ClubRecruitment.Application.Common.Utilities;

public static class TimeZoneHelper
{
    public const string DefaultTimeZoneId = "Asia/Ho_Chi_Minh";

    public static DateTime EnsureUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    public static DateTimeOffset ToConfiguredOffset(DateTime utcDateTime, string? timeZoneId = null)
    {
        var normalizedUtc = EnsureUtc(utcDateTime);
        var tz = ResolveTimeZone(timeZoneId ?? DefaultTimeZoneId);
        return TimeZoneInfo.ConvertTime(new DateTimeOffset(normalizedUtc, TimeSpan.Zero), tz);
    }

    public static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var tz))
        {
            return tz;
        }

        if (string.Equals(timeZoneId, "Asia/Ho_Chi_Minh", StringComparison.OrdinalIgnoreCase) &&
            TimeZoneInfo.TryFindSystemTimeZoneById("SE Asia Standard Time", out var windowsTz))
        {
            return windowsTz;
        }

        return TimeZoneInfo.Utc;
    }
}
