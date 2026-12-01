using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/campaigns")]
public sealed class CampaignsController(ICampaignService campaignService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<PublicCampaignSummaryResponse>>> GetPublicCampaigns(
        [FromQuery] Guid? clubId,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.GetPublicCampaignsAsync(clubId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{campaignId:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<PublicCampaignDetailResponse>> GetPublicCampaignDetail(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.GetPublicCampaignDetailAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("manage")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<ManagedCampaignResponse>>> GetManagedCampaigns(
        [FromQuery] Guid? clubId,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.GetManagedCampaignsAsync(clubId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("manage/{campaignId:guid}")]
    [Authorize]
    public async Task<ActionResult<ManagedCampaignResponse>> GetManagedCampaignDetail(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.GetManagedCampaignDetailAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<ManagedCampaignResponse>> CreateDraft(
        [FromBody] CreateCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.CreateDraftAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetManagedCampaignDetail), new { campaignId = result.Id }, result);
    }

    [HttpPut("{campaignId:guid}")]
    [Authorize]
    public async Task<ActionResult<ManagedCampaignResponse>> UpdateCampaign(
        Guid campaignId,
        [FromBody] UpdateCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.UpdateCampaignAsync(campaignId, request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{campaignId:guid}/publish")]
    [Authorize]
    public async Task<ActionResult<ManagedCampaignResponse>> PublishCampaign(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.PublishCampaignAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{campaignId:guid}/close")]
    [Authorize]
    public async Task<ActionResult<ManagedCampaignResponse>> CloseCampaign(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.CloseCampaignAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{campaignId:guid}/cancel")]
    [Authorize]
    public async Task<ActionResult<ManagedCampaignResponse>> CancelCampaign(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.CancelCampaignAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{campaignId:guid}/questions")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<CampaignQuestionResponse>>> GetManagedQuestions(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.GetManagedCampaignQuestionsAsync(campaignId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{campaignId:guid}/questions")]
    [Authorize]
    public async Task<ActionResult<CampaignQuestionResponse>> CreateQuestion(
        Guid campaignId,
        [FromBody] UpsertCampaignQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.CreateCampaignQuestionAsync(campaignId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("{campaignId:guid}/questions/{questionId:guid}")]
    [Authorize]
    public async Task<ActionResult<CampaignQuestionResponse>> UpdateQuestion(
        Guid campaignId,
        Guid questionId,
        [FromBody] UpsertCampaignQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await campaignService.UpdateCampaignQuestionAsync(campaignId, questionId, request, cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{campaignId:guid}/questions/{questionId:guid}")]
    [Authorize]
    public async Task<IActionResult> DeactivateQuestion(
        Guid campaignId,
        Guid questionId,
        CancellationToken cancellationToken)
    {
        await campaignService.DeactivateCampaignQuestionAsync(campaignId, questionId, cancellationToken);
        return NoContent();
    }
}
