using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Evaluations;

public sealed record EvaluationPrivateDto(
    Guid Id,
    Guid ApplicationId,
    Guid InterviewSlotId,
    Guid InterviewerId,
    string InterviewerName,
    int RoundNumber,
    decimal CommunicationScore,
    decimal TechnicalScore,
    decimal CultureFitScore,
    decimal TotalScore,
    EvaluationRecommendation Recommendation,
    string InternalNotes,
    DateTime UpdatedAtUtc);

public sealed record EvaluationSummaryRowDto(
    Guid ApplicationId,
    string ApplicantName,
    string ApplicantEmail,
    ApplicationStatus ApplicationStatus,
    int RoundNumber,
    int EvaluationCount,
    decimal? AverageTotalScore,
    IReadOnlyList<EvaluationPrivateDto> Evaluations);
