using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubPass.Api.Features.Applications;

/// <summary>T8 staff side: INTERVIEWER callers only see applications booked into their assigned slots.</summary>
[ApiController]
[Authorize]
public sealed class StaffApplicationsController(StaffApplicationService applications) : ControllerBase
{
    /// <summary>Applications of a campaign, oldest first. <paramref name="search"/> matches name, student ID or email.</summary>
    [HttpGet("api/campaigns/{campaignId:guid}/applications")]
    public Task<List<ApplicationSummaryResponse>> List(Guid campaignId, [FromQuery] string? search) =>
        applications.ListAsync(campaignId, search);

    [HttpGet("api/applications/{applicationId:guid}")]
    public Task<ApplicationDetailResponse> Get(Guid applicationId) => applications.GetAsync(applicationId);
}
