using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
[Route("api/applications")]
public sealed class ApplicationsController : ControllerBase
{
    private readonly IApplicationService _service;

    public ApplicationsController(IApplicationService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    [HttpPost]
    [Authorize(Roles = "Applicant")]
    public async Task<ActionResult<ApplicationDto>> Create(
        [FromBody] CreateApplicationRequest request,
        CancellationToken cancellationToken)
    {
        var application = await _service.CreateAsync(request, cancellationToken);
        return Created($"/api/applications/{application.Id}", application);
    }

    [HttpGet("mine")]
    [Authorize(Roles = "Applicant")]
    public async Task<ActionResult<IReadOnlyList<ApplicationDto>>> ListMine(CancellationToken cancellationToken) =>
        Ok(await _service.ListMineAsync(cancellationToken));

    /// <summary>Applicants see only their own application; club managers only their club's. Never includes evaluation notes.</summary>
    [HttpGet("{applicationId:guid}")]
    public async Task<ActionResult<ApplicationDto>> GetById(Guid applicationId, CancellationToken cancellationToken) =>
        Ok(await _service.GetByIdAsync(applicationId, cancellationToken));

    [HttpGet("~/api/campaigns/{campaignId:guid}/applications")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<IReadOnlyList<ApplicationDto>>> ListByCampaign(
        Guid campaignId,
        CancellationToken cancellationToken) =>
        Ok(await _service.ListByCampaignAsync(campaignId, cancellationToken));

    /// <summary>Screening decision: Submitted -> ApprovedForRound1 (Approve = true) or Rejected.</summary>
    [HttpPatch("{applicationId:guid}/round1-eligibility")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<ApplicationDto>> SetRound1Eligibility(
        Guid applicationId,
        [FromBody] Round1EligibilityRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.SetRound1EligibilityAsync(applicationId, request, cancellationToken));
}
