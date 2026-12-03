using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClubRecruitment.Application.Services;

namespace ClubRecruitment.API.Common;

/// <summary>
/// All times in the API are UTC. Incoming values must carry an offset ("Z" or "+07:00") and are converted
/// to UTC, so a time without a zone can never be misread; outgoing values are always written with "Z".
/// </summary>
public sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        if (text is null
            || !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            || !HasExplicitOffset(text))
        {
            throw new JsonException("Thời gian phải theo ISO 8601 và có múi giờ, ví dụ 2026-12-03T08:00:00Z.");
        }

        return value.UtcDateTime;
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        writer.WriteStringValue(utc.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture));
    }

    private static bool HasExplicitOffset(string text)
    {
        var timeStart = text.IndexOf('T');
        if (timeStart < 0)
        {
            return false;
        }

        var time = text.AsSpan(timeStart);
        return time.EndsWith("Z", StringComparison.OrdinalIgnoreCase) || time.LastIndexOfAny('+', '-') > 0;
    }
}
