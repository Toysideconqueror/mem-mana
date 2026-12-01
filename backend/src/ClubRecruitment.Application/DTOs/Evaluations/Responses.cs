using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Evaluations;

public sealed record EvaluationCriterionResponse(
    Guid Id,
    Guid CampaignId,
    string Name,
    string? Description,
    decimal MinScore,
    decimal MaxScore,
    decimal Weight,
    int DisplayOrder,
    bool IsActive);

public sealed record EvaluationDetailResponse(
    Guid CriterionId,
    string CriterionName,
    decimal Score,
    decimal Weight,
    string? Comment);

public sealed record InterviewEvaluationResponse(
    Guid Id,
    Guid ApplicationId,
    string ApplicantFullName,
    string StudentCode,
    Guid SlotId,
    Guid InterviewerUserId,
    string InterviewerFullName,
    EvaluationStatus Status,
    decimal TotalWeightedScore,
    string? OverallComment,
    DateTime? SubmittedAtUtc,
    IReadOnlyList<EvaluationDetailResponse> Details);

public sealed record EvaluationViewPermissionResponse(
    Guid Id,
    Guid CampaignId,
    Guid ViewerUserId,
    Guid? SlotId,
    Guid? EvaluationId,
    bool IsActive,
    DateTime GrantedAtUtc);
