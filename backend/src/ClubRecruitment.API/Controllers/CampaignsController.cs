using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/campaigns")]
public sealed class CampaignsController : ControllerBase
{
    private readonly ICampaignService _service;

    public CampaignsController(ICampaignService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CampaignDto>>> List(
        [FromQuery] Guid? clubId,
        [FromQuery] CampaignStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await _service.ListAsync(clubId, status, cancellationToken));

    [HttpGet("{campaignId:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<CampaignDto>> GetById(
        Guid campaignId, CancellationToken cancellationToken) =>
        Ok(await _service.GetByIdAsync(campaignId, cancellationToken));

    [HttpPost]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<CampaignDto>> Create(
        [FromBody] CreateCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var campaign = await _service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { campaignId = campaign.Id }, campaign);
    }

    [HttpPut("{campaignId:guid}")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<CampaignDto>> Update(
        Guid campaignId,
        [FromBody] UpdateCampaignRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.UpdateAsync(campaignId, request, cancellationToken));

    [HttpPatch("{campaignId:guid}/status")]
    [Authorize(Roles = "Admin,ClubManager")]
    public async Task<ActionResult<CampaignDto>> UpdateStatus(
        Guid campaignId,
        [FromBody] UpdateCampaignStatusRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.UpdateStatusAsync(campaignId, request, cancellationToken));
}
