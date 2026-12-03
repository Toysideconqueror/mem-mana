using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

/// <summary>T7: anonymous; only PUBLISHED and CLOSED campaigns of active clubs.</summary>
[ApiController]
[Route("api/public/campaigns")]
public sealed class PublicCampaignsController(CampaignService campaigns) : ControllerBase
{
    [HttpGet]
    public Task<List<PublicCampaignResponse>> List([FromQuery] Guid? clubId) => campaigns.ListPublicAsync(clubId);

    [HttpGet("{campaignId:guid}")]
    public Task<PublicCampaignResponse> Get(Guid campaignId) => campaigns.GetPublicAsync(campaignId);
}
