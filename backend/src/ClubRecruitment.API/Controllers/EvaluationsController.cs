using System.Text;
using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/evaluations")]
[Authorize]
public sealed class EvaluationsController(IEvaluationService evaluationService) : ControllerBase
{
    [HttpPost("campaigns/{campaignId:guid}/criteria")]
    public async Task<ActionResult<EvaluationCriterionResponse>> CreateCriterion(
        Guid campaignId,
        [FromBody] CreateEvaluationCriterionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await evaluationService.CreateCriterionAsync(campaignId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("campaigns/{campaignId:guid}/criteria")]
    public async Task<ActionResult<IReadOnlyList<EvaluationCriterionResponse>>> GetCriteria(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await evaluationService.GetCampaignCriteriaAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<InterviewEvaluationResponse>> SaveEvaluation(
        [FromBody] UpsertEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await evaluationService.SaveEvaluationAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPut("{evaluationId:guid}")]
    public async Task<ActionResult<InterviewEvaluationResponse>> UpdateEvaluation(
        Guid evaluationId,
        [FromBody] UpdateEvaluationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await evaluationService.UpdateEvaluationByIdAsync(evaluationId, request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("applications/{applicationId:guid}")]
    public async Task<ActionResult<IReadOnlyList<InterviewEvaluationResponse>>> GetApplicationEvaluations(
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        var result = await evaluationService.GetApplicationEvaluationsAsync(applicationId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("view-permissions")]
    public async Task<ActionResult<EvaluationViewPermissionResponse>> GrantViewPermission(
        [FromBody] GrantEvaluationViewPermissionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await evaluationService.GrantViewPermissionAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("view-permissions/{viewPermissionId:guid}/revoke")]
    public async Task<IActionResult> RevokeViewPermission(
        Guid viewPermissionId,
        CancellationToken cancellationToken)
    {
        await evaluationService.RevokeViewPermissionAsync(viewPermissionId, cancellationToken);
        return NoContent();
    }

    [HttpGet("campaigns/{campaignId:guid}/export")]
    public async Task<IActionResult> ExportCampaignEvaluationsCsv(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var csv = await evaluationService.ExportCampaignEvaluationsCsvAsync(campaignId, cancellationToken);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"evaluations-{campaignId}.csv");
    }
}
