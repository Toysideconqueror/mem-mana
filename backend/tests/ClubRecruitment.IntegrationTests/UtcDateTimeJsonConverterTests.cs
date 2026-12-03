using System.Text.Json;
using ClubRecruitment.API.Common;

namespace ClubRecruitment.IntegrationTests;

public sealed class UtcDateTimeJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new UtcDateTimeJsonConverter() } };

    [Theory]
    [InlineData("\"2026-12-03T15:00:00+07:00\"")]
    [InlineData("\"2026-12-03T08:00:00Z\"")]
    public void Read_ConvertsAnyOffsetToUtc(string json)
    {
        var value = JsonSerializer.Deserialize<DateTime>(json, Options);

        Assert.Equal(new DateTime(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc), value);
        Assert.Equal(DateTimeKind.Utc, value.Kind);
    }

    [Theory]
    [InlineData("\"2026-12-03T08:00:00\"")]
    [InlineData("\"2026-12-03\"")]
    [InlineData("\"not a date\"")]
    public void Read_RejectsTimesWithoutZone(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DateTime>(json, Options));
    }

    [Fact]
    public void Write_AlwaysUsesZ()
    {
        var json = JsonSerializer.Serialize(new DateTime(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc), Options);

        Assert.Equal("\"2026-12-03T08:00:00Z\"", json);
    }
}
