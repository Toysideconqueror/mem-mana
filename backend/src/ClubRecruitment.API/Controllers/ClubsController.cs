using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/clubs")]
public sealed class ClubsController(
    IClubService clubService,
    ICampaignService campaignService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ClubSummaryResponse>>> GetPublicClubs(CancellationToken cancellationToken)
    {
        var clubs = await clubService.GetPublicClubsAsync(cancellationToken);
        return Ok(clubs);
    }

    [HttpGet("{clubId:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<ClubDetailResponse>> GetPublicClubById(Guid clubId, CancellationToken cancellationToken)
    {
        var club = await clubService.GetPublicClubByIdAsync(clubId, cancellationToken);
        return Ok(club);
    }

    [HttpGet("{clubId:guid}/campaigns")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<PublicCampaignSummaryResponse>>> GetPublicClubCampaigns(
        Guid clubId,
        CancellationToken cancellationToken)
    {
        await clubService.GetPublicClubByIdAsync(clubId, cancellationToken);
        var campaigns = await campaignService.GetPublicCampaignsAsync(clubId, cancellationToken);
        return Ok(campaigns);
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<ClubDetailResponse>> CreateClub(
        [FromBody] CreateClubRequest request,
        CancellationToken cancellationToken)
    {
        var club = await clubService.CreateClubAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetPublicClubById), new { clubId = club.Id }, club);
    }

    [HttpPut("{clubId:guid}")]
    [Authorize]
    public async Task<ActionResult<ClubDetailResponse>> UpdateClub(
        Guid clubId,
        [FromBody] UpdateClubRequest request,
        CancellationToken cancellationToken)
    {
        var club = await clubService.UpdateClubAsync(clubId, request, cancellationToken);
        return Ok(club);
    }
}
