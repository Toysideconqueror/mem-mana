using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
public sealed class EvaluationsController(EvaluationService evaluations) : ControllerBase
{
    [HttpGet("api/campaigns/{campaignId:guid}/criteria")]
    public Task<List<CriterionResponse>> ListCriteria(Guid campaignId) => evaluations.ListCriteriaAsync(campaignId);

    [HttpPost("api/campaigns/{campaignId:guid}/criteria")]
    public async Task<ActionResult<CriterionResponse>> CreateCriterion(Guid campaignId, CreateCriterionRequest request) =>
        StatusCode(StatusCodes.Status201Created, await evaluations.CreateCriterionAsync(campaignId, request));

    [HttpPut("api/campaigns/{campaignId:guid}/criteria/{criterionId:guid}")]
    public Task<CriterionResponse> UpdateCriterion(Guid campaignId, Guid criterionId, UpdateCriterionRequest request) =>
        evaluations.UpdateCriterionAsync(campaignId, criterionId, request);

    [HttpGet("api/applications/{applicationId:guid}/evaluations")]
    public Task<List<EvaluationResponse>> List(Guid applicationId) => evaluations.ListAsync(applicationId);

    [HttpPost("api/applications/{applicationId:guid}/evaluations")]
    public async Task<ActionResult<EvaluationResponse>> Create(Guid applicationId, SaveEvaluationRequest request) =>
        StatusCode(StatusCodes.Status201Created, await evaluations.CreateAsync(applicationId, request));

    [HttpPut("api/evaluations/{evaluationId:guid}")]
    public Task<EvaluationResponse> Update(Guid evaluationId, SaveEvaluationRequest request) =>
        evaluations.UpdateAsync(evaluationId, request);

    [HttpPost("api/evaluations/{evaluationId:guid}/submit")]
    public Task<EvaluationResponse> Submit(Guid evaluationId) => evaluations.SubmitAsync(evaluationId);

    [HttpGet("api/campaigns/{campaignId:guid}/evaluation-viewers")]
    public Task<List<EvaluationViewerResponse>> ListViewers(Guid campaignId) => evaluations.ListViewersAsync(campaignId);

    [HttpPost("api/campaigns/{campaignId:guid}/evaluation-viewers")]
    public async Task<ActionResult<EvaluationViewerResponse>> GrantViewer(Guid campaignId,
        GrantEvaluationViewerRequest request) =>
        StatusCode(StatusCodes.Status201Created, await evaluations.GrantViewerAsync(campaignId, request));

    [HttpDelete("api/campaigns/{campaignId:guid}/evaluation-viewers/{grantId:guid}")]
    public async Task<IActionResult> RevokeViewer(Guid campaignId, Guid grantId)
    {
        await evaluations.RevokeViewerAsync(campaignId, grantId);
        return NoContent();
    }
}
