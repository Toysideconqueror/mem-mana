using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Campaigns;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
public sealed class CampaignsController(CampaignService campaigns) : ControllerBase
{
    [HttpGet("api/clubs/{clubId:guid}/campaigns")]
    public Task<List<CampaignResponse>> List(Guid clubId, [FromQuery] CampaignStatus? status) =>
        campaigns.ListAsync(clubId, status);

    [HttpPost("api/clubs/{clubId:guid}/campaigns")]
    [ProducesResponseType<CampaignResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(Guid clubId, CampaignRequest request) =>
        StatusCode(StatusCodes.Status201Created, await campaigns.CreateAsync(clubId, request));

    [HttpGet("api/campaigns/{campaignId:guid}")]
    public Task<CampaignResponse> Get(Guid campaignId) => campaigns.GetAsync(campaignId);

    [HttpPut("api/campaigns/{campaignId:guid}")]
    public Task<CampaignResponse> Update(Guid campaignId, CampaignRequest request) =>
        campaigns.UpdateAsync(campaignId, request);

    [HttpPost("api/campaigns/{campaignId:guid}/publish")]
    public Task<CampaignResponse> Publish(Guid campaignId) => campaigns.PublishAsync(campaignId);

    [HttpPost("api/campaigns/{campaignId:guid}/close")]
    public Task<CampaignResponse> Close(Guid campaignId) => campaigns.CloseAsync(campaignId);

    [HttpPost("api/campaigns/{campaignId:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(Guid campaignId)
    {
        await campaigns.CancelAsync(campaignId);
        return NoContent();
    }
}
