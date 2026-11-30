using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/campaigns")]
public sealed class CampaignsController : ControllerBase
{
    public CampaignsController(ICampaignService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
