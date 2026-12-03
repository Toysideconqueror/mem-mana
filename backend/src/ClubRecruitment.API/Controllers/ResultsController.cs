using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.DTOs.Results;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
[Route("api/results")]
public sealed class ResultsController : ControllerBase
{
    private readonly IResultService _service;

    public ResultsController(IResultService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    [HttpPost("round1/{applicationId:guid}")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<ApplicationDto>> DecideRound1(
        Guid applicationId,
        [FromBody] Round1DecisionRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.DecideRound1Async(applicationId, request, cancellationToken));

    [HttpPost("final/{applicationId:guid}")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<ApplicationDto>> DecideFinal(
        Guid applicationId,
        [FromBody] FinalDecisionRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.DecideFinalAsync(applicationId, request, cancellationToken));

    [HttpGet("campaign/{campaignId:guid}/funnel")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<CampaignFunnelDto>> GetFunnel(
        Guid campaignId,
        CancellationToken cancellationToken) =>
        Ok(await _service.GetCampaignFunnelAsync(campaignId, cancellationToken));

    /// <summary>Applicant-safe result: status and outcomes only, never scores or internal notes.</summary>
    [HttpGet("application/{applicationId:guid}/public")]
    [Authorize(Roles = "Applicant,Admin,ClubManager")]
    public async Task<ActionResult<ApplicantResultDto>> GetPublicResult(
        Guid applicationId,
        CancellationToken cancellationToken) =>
        Ok(await _service.GetApplicantPublicResultAsync(applicationId, cancellationToken));
}
