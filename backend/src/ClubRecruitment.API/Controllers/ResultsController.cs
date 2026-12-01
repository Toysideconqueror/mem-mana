using ClubRecruitment.Application.DTOs.Results;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/results")]
[Authorize]
public sealed class ResultsController(IResultService resultService) : ControllerBase
{
    [HttpGet("campaigns/{campaignId:guid}/round2-summary")]
    public async Task<ActionResult<IReadOnlyList<Round2CandidateAggregationResponse>>> GetRound2Aggregation(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await resultService.GetRound2AggregationAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpPut("applications/{applicationId:guid}/round2")]
    public async Task<ActionResult<RoundResultDetailResponse>> RecordRound2Decision(
        Guid applicationId,
        [FromBody] RecordRound2DecisionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await resultService.RecordRound2DecisionAsync(applicationId, request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("campaigns/{campaignId:guid}/round2/publish")]
    public async Task<ActionResult<PublishRound2SummaryResponse>> PublishRound2Results(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await resultService.PublishRound2ResultsAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("round-results/{roundResultId:guid}/override")]
    public async Task<ActionResult<RoundResultDetailResponse>> OverridePublishedResult(
        Guid roundResultId,
        [FromBody] OverridePublishedResultRequest request,
        CancellationToken cancellationToken)
    {
        var result = await resultService.OverridePublishedResultAsync(roundResultId, request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("round-results/{roundResultId:guid}/history")]
    public async Task<ActionResult<IReadOnlyList<RoundResultHistoryResponse>>> GetRoundResultHistory(
        Guid roundResultId,
        CancellationToken cancellationToken)
    {
        var result = await resultService.GetRoundResultHistoryAsync(roundResultId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("campaigns/{campaignId:guid}/statistics")]
    public async Task<ActionResult<CampaignStatisticsResponse>> GetCampaignStatistics(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await resultService.GetCampaignStatisticsAsync(campaignId, cancellationToken);
        return Ok(result);
    }
}
