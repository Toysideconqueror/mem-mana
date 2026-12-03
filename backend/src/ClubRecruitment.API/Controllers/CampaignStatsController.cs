using System.Globalization;
using ClubRecruitment.Application.DTOs.Stats;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
public sealed class CampaignStatsController(CampaignStatsService stats) : ControllerBase
{
    [HttpGet("api/campaigns/{campaignId:guid}/stats")]
    public Task<CampaignStatsResponse> Get(Guid campaignId) => stats.GetAsync(campaignId);
}
