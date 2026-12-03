using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
[Route("api/evaluations")]
public sealed class EvaluationsController : ControllerBase
{
    private readonly IEvaluationService _service;

    public EvaluationsController(IEvaluationService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    /// <summary>Create or update the current interviewer's evaluation for the slot's round.</summary>
    [HttpPost]
    [Authorize(Roles = "Interviewer")]
    public async Task<ActionResult<EvaluationPrivateDto>> Submit(
        [FromBody] SubmitEvaluationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.SubmitAsync(request, cancellationToken));

    [HttpGet("application/{applicationId:guid}")]
    [Authorize(Roles = "Admin,ClubManager,Interviewer")]
    public async Task<ActionResult<IReadOnlyList<EvaluationPrivateDto>>> ListByApplication(
        Guid applicationId,
        [FromQuery] int? roundNumber,
        CancellationToken cancellationToken) =>
        Ok(await _service.ListByApplicationAsync(applicationId, roundNumber, cancellationToken));

    [HttpGet("~/api/campaigns/{campaignId:guid}/evaluations")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<IReadOnlyList<EvaluationSummaryRowDto>>> ListByCampaign(
        Guid campaignId,
        [FromQuery] int? roundNumber,
        CancellationToken cancellationToken) =>
        Ok(await _service.ListByCampaignAsync(campaignId, roundNumber, cancellationToken));
}
