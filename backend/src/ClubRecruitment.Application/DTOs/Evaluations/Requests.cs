namespace ClubRecruitment.Application.DTOs.Evaluations;

/// <summary>POST /api/campaigns/{id}/criteria. Scores are whole numbers in [MinScore, MaxScore], 0 ≤ min &lt; max ≤ 100.</summary>
public sealed record CreateCriterionRequest(string? Name, string? Description, int? MinScore, int? MaxScore, int? Order);

/// <summary>
/// PUT /api/campaigns/{id}/criteria/{criterionId}. Min/max cannot change once an evaluation scored this criterion
/// (409 CRITERION_IN_USE); set IsActive = false to stop using it.
/// </summary>
public sealed record UpdateCriterionRequest(
    string? Name,
    string? Description,
    int? MinScore,
    int? MaxScore,
    int? Order,
    bool? IsActive);

/// <summary>
/// POST /api/applications/{id}/evaluations and PUT /api/evaluations/{id}. Each score sent is set (added or
/// replaced); scores not sent are kept. A draft may be partial; submit needs every active criterion.
/// </summary>
public sealed record SaveEvaluationRequest(string? Comment, List<EvaluationScoreRequest>? Scores);

public sealed record EvaluationScoreRequest(Guid? CriterionId, int? Score, string? Comment);

/// <summary>POST /api/campaigns/{id}/evaluation-viewers: the RECRUITER club permission to grant.</summary>
public sealed record GrantEvaluationViewerRequest(Guid? PermissionId);
