using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.DTOs.EmailDeliveries;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
public sealed class EmailDeliveriesController(EmailDeliveryService deliveries) : ControllerBase
{
    /// <summary>The 200 most recent emails of the club, newest first. status/type in UPPER_SNAKE, as in responses.</summary>
    [HttpGet("api/clubs/{clubId:guid}/email-deliveries")]
    public Task<List<EmailDeliveryResponse>> List(Guid clubId, [FromQuery] string? status, [FromQuery] string? type) =>
        deliveries.ListAsync(clubId, Parse<EmailDeliveryStatus>(status, "status"), Parse<EmailType>(type, "type"));

    [HttpPost("api/email-deliveries/{deliveryId:guid}/retry")]
    public Task<EmailDeliveryResponse> Retry(Guid deliveryId) => deliveries.RetryAsync(deliveryId);

    /// <summary>"APPLICATION_RECEIVED" → EmailType.ApplicationReceived (the default binder only knows "ApplicationReceived").</summary>
    private static TEnum? Parse<TEnum>(string? value, string field) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var name = value.Replace("_", "", StringComparison.Ordinal);
        return Enum.TryParse<TEnum>(name, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) &&
               !name.Any(char.IsDigit)
            ? parsed
            : throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]> { [field] = [$"Giá trị '{value}' không hợp lệ."] });
    }
}
