using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Evaluations;

public sealed record SubmitEvaluationRequest(
    Guid ApplicationId,
    Guid InterviewSlotId,
    decimal CommunicationScore,
    decimal TechnicalScore,
    decimal CultureFitScore,
    EvaluationRecommendation Recommendation,
    string InternalNotes);
