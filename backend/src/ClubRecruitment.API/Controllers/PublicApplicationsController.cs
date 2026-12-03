using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

/// <summary>Applicants have no account: submitting needs no login.</summary>
[ApiController]
[Route("api/public/campaigns/{campaignId:guid}/applications")]
public sealed class PublicApplicationsController(ApplicationService applications) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<ApplicationSubmittedResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Submit(Guid campaignId, SubmitApplicationRequest request, CancellationToken cancellationToken)
    {
        var submitted = await applications.SubmitAsync(campaignId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, submitted);
    }
}
