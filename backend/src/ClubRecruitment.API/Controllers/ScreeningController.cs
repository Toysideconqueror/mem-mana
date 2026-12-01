using ClubRecruitment.Application.DTOs.Screening;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/screening")]
[Authorize]
public sealed class ScreeningController(IScreeningService screeningService) : ControllerBase
{
    [HttpPut("applications/{applicationId:guid}")]
    public async Task<ActionResult<ScreeningResultResponse>> RecordDecision(
        Guid applicationId,
        [FromBody] RecordScreeningDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await screeningService.RecordScreeningDecisionAsync(applicationId, request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("campaigns/{campaignId:guid}/publish")]
    public async Task<ActionResult<PublishScreeningSummaryResponse>> PublishScreeningResults(
        Guid campaignId,
        [FromBody] PublishScreeningResultsRequest request,
        CancellationToken cancellationToken)
    {
        var summary = await screeningService.PublishScreeningResultsAsync(campaignId, request, cancellationToken);
        return Ok(summary);
    }

    [HttpGet("campaigns/{campaignId:guid}")]
    public async Task<ActionResult<IReadOnlyList<ScreeningResultResponse>>> GetCampaignScreeningResults(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var results = await screeningService.GetCampaignScreeningResultsAsync(campaignId, cancellationToken);
        return Ok(results);
    }
}
