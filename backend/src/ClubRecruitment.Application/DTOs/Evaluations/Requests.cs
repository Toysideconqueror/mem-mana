using System.ComponentModel.DataAnnotations;

namespace ClubRecruitment.Application.DTOs.Evaluations;

public sealed record CreateEvaluationCriterionRequest(
    [Required][MaxLength(200)] string Name,
    [MaxLength(1000)] string? Description,
    decimal MinScore,
    decimal MaxScore,
    decimal Weight,
    int DisplayOrder);

public sealed record EvaluationScoreItemRequest(
    [Required] Guid CriterionId,
    decimal Score,
    [MaxLength(2000)] string? Comment);

public sealed record UpsertEvaluationRequest(
    [Required] Guid ApplicationId,
    [MaxLength(4000)] string? OverallComment,
    bool Submit,
    [Required] IReadOnlyList<EvaluationScoreItemRequest> Details);

public sealed record UpdateEvaluationRequest(
    [MaxLength(4000)] string? OverallComment,
    bool Submit,
    [Required] IReadOnlyList<EvaluationScoreItemRequest> Details);

public sealed record GrantEvaluationViewPermissionRequest(
    [Required] Guid CampaignId,
    [Required] Guid ViewerUserId,
    Guid? SlotId = null,
    Guid? EvaluationId = null);
