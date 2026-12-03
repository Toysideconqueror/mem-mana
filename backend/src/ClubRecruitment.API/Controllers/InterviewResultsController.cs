using ClubRecruitment.Application.DTOs.InterviewResults;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
public sealed class InterviewResultsController(InterviewResultService results) : ControllerBase
{
    [HttpGet("api/campaigns/{campaignId:guid}/interview-summary")]
    public Task<InterviewSummaryResponse> Summary(Guid campaignId) => results.SummaryAsync(campaignId);

    [HttpPut("api/applications/{applicationId:guid}/interview-result")]
    public Task<InterviewResultResponse> Save(Guid applicationId, SaveInterviewResultRequest request) =>
        results.SaveAsync(applicationId, request);

    [HttpPost("api/campaigns/{campaignId:guid}/interview/publish")]
    public Task<InterviewPublishResponse> Publish(Guid campaignId) => results.PublishAsync(campaignId);

    [HttpGet("api/applications/{applicationId:guid}/result-history")]
    public Task<List<ResultHistoryResponse>> History(Guid applicationId) => results.HistoryAsync(applicationId);
}
