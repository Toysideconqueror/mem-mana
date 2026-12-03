using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.StaffPermissions;

namespace ClubRecruitment.Application.DTOs.Evaluations;

public sealed record CriterionResponse(
    Guid Id,
    Guid CampaignId,
    string Name,
    string? Description,
    int MinScore,
    int MaxScore,
    int Order,
    bool IsActive);

/// <summary>An evaluation as staff with read access see it. Never returned to applicants.</summary>
public sealed record EvaluationResponse(
    Guid Id,
    Guid ApplicationId,
    Guid SlotId,
    string InterviewerEmail,
    EvaluationStatus Status,
    string? Comment,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? SubmittedAt,
    /// <summary>True when the caller wrote it (only the author may edit or submit).</summary>
    bool IsMine,
    List<EvaluationScoreResponse> Scores);

public sealed record EvaluationScoreResponse(Guid CriterionId, string CriterionName, int Score, string? Comment);

public sealed record EvaluationViewerResponse(
    Guid Id,
    Guid CampaignId,
    Guid PermissionId,
    string Email,
    PermissionStatus Status,
    string GrantedBy,
    DateTime GrantedAt,
    string? RevokedBy,
    DateTime? RevokedAt);
