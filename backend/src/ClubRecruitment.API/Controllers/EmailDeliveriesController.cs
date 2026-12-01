using ClubRecruitment.Application.DTOs.EmailDeliveries;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/email-deliveries")]
[Authorize]
public sealed class EmailDeliveriesController(IEmailDeliveryService emailDeliveryService) : ControllerBase
{
    [HttpGet("clubs/{clubId:guid}")]
    public async Task<ActionResult<IReadOnlyList<EmailDeliveryResponse>>> GetClubDeliveries(
        Guid clubId,
        [FromQuery] EmailDeliveryStatus? status,
        CancellationToken cancellationToken)
    {
        var result = await emailDeliveryService.GetClubDeliveriesAsync(clubId, status, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{emailDeliveryId:guid}/retry")]
    public async Task<ActionResult<EmailDeliveryResponse>> RetryDelivery(
        Guid emailDeliveryId,
        CancellationToken cancellationToken)
    {
        var result = await emailDeliveryService.RetryDeliveryAsync(emailDeliveryId, cancellationToken);
        return Ok(result);
    }
}
