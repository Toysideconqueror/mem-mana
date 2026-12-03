using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace ClubRecruitment.Application.Common;

/// <summary>
/// Data is stored and exchanged in UTC; only text shown to people (emails) is converted to the
/// configured display time zone (App:TimeZone, default Asia/Ho_Chi_Minh).
/// </summary>
public sealed class AppTime(IConfiguration configuration)
{
    private readonly TimeZoneInfo _zone =
        TimeZoneInfo.FindSystemTimeZoneById(configuration["App:TimeZone"] ?? "Asia/Ho_Chi_Minh");

    public string Format(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zone)
            .ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture);
}
