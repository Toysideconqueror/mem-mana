using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/applications")]
public sealed class ApplicationsController(IApplicationService applicationService) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<SubmitApplicationResponse>> SubmitApplication(
        [FromBody] SubmitApplicationRequest request,
        CancellationToken cancellationToken)
    {
        var response = await applicationService.SubmitApplicationAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("lookup")]
    [AllowAnonymous]
    public async Task<ActionResult<LookupApplicationStatusResponse>> LookupApplicationStatus(
        [FromBody] LookupApplicationRequest request,
        CancellationToken cancellationToken)
    {
        var response = await applicationService.LookupApplicationByTokenAsync(request.Token, cancellationToken);
        return Ok(response);
    }

    [HttpGet("lookup")]
    [AllowAnonymous]
    public async Task<ActionResult<LookupApplicationStatusResponse>> LookupApplicationStatusByHeader(
        [FromHeader(Name = "X-Application-Token")] string token,
        CancellationToken cancellationToken)
    {
        var response = await applicationService.LookupApplicationByTokenAsync(token, cancellationToken);
        return Ok(response);
    }

    [HttpGet("campaigns/{campaignId:guid}")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<ManagedApplicationResponse>>> GetCampaignApplications(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var response = await applicationService.GetCampaignApplicationsAsync(campaignId, cancellationToken);
        return Ok(response);
    }

    [HttpGet("{applicationId:guid}")]
    [Authorize]
    public async Task<ActionResult<ManagedApplicationResponse>> GetApplicationById(
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        var response = await applicationService.GetManagedApplicationByIdAsync(applicationId, cancellationToken);
        return Ok(response);
    }
}
