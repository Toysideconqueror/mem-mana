using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubPass.Api.Features.Screening;

[ApiController]
[Authorize]
public sealed class ScreeningController(ScreeningService screening) : ControllerBase
{
    [HttpPut("api/applications/{applicationId:guid}/screening-result")]
    public Task<ScreeningResultResponse> SaveResult(Guid applicationId, SaveScreeningResultRequest request) =>
        screening.SaveResultAsync(applicationId, request);

    [HttpPost("api/campaigns/{campaignId:guid}/screening/publish")]
    public Task<ScreeningPublishResponse> Publish(Guid campaignId, PublishScreeningRequest request,
        CancellationToken cancellationToken) =>
        screening.PublishAsync(campaignId, request, cancellationToken);
}
