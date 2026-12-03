using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Screening;

namespace ClubRecruitment.Application.DTOs.InterviewResults;

/// <summary>GET /api/campaigns/{id}/interview-summary: only for callers who may read every evaluation (T17).</summary>
public sealed record InterviewSummaryResponse(List<CriterionResponse> Criteria, List<InterviewSummaryRowResponse> Rows);

/// <summary>One invited applicant. Averages use SUBMITTED evaluations only; the decision is never automatic.</summary>
public sealed record InterviewSummaryRowResponse(
    Guid ApplicationId,
    string FullName,
    string StudentId,
    string Email,
    Guid? SlotId,
    DateTime? SlotStartAt,
    int SubmittedEvaluations,
    int DraftEvaluations,
    /// <summary>Average over submitted evaluations of the sum of their scores; null when none.</summary>
    double? AverageTotal,
    List<CriterionAverageResponse> CriterionAverages,
    RoundDecision? Decision,
    string? Note,
    bool IsPublished);

public sealed record CriterionAverageResponse(Guid CriterionId, double? Average);

public sealed record InterviewResultResponse(
    Guid ApplicationId,
    RoundDecision Decision,
    string? Note,
    string? DecidedBy,
    DateTime? DecidedAt,
    bool IsPublished,
    DateTime? PublishedAt);

/// <summary>What this publish call changed. Calling it again publishes nothing new and sends no email.</summary>
public sealed record InterviewPublishResponse(int PublishedCount, int PassCount, int FailCount);

/// <summary>GET /api/applications/{id}/result-history: changes made after a round was published.</summary>
public sealed record ResultHistoryResponse(
    Guid Id,
    RoundType RoundType,
    RoundDecision OldDecision,
    RoundDecision NewDecision,
    string Reason,
    string ChangedBy,
    DateTime ChangedAt);
