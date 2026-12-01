using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Results;

public sealed record Round2CandidateAggregationResponse(
    Guid ApplicationId,
    string ApplicantFullName,
    string StudentCode,
    int PermittedSubmittedEvaluationCount,
    decimal? AverageWeightedScore,
    Guid? RoundResultId,
    RoundDecision? Decision,
    bool IsPublished);

public sealed record RoundResultDetailResponse(
    Guid Id,
    Guid ApplicationId,
    string ApplicantFullName,
    string StudentCode,
    Guid CampaignRoundId,
    CampaignRoundType RoundType,
    RoundDecision Decision,
    string? InternalNote,
    bool IsPublished,
    DateTime DecidedAtUtc,
    DateTime? PublishedAtUtc,
    string? EmailNotificationError);

public sealed record PublishRound2SummaryResponse(
    Guid CampaignId,
    int PublishedCount,
    int PassedCount,
    int FailedCount,
    int EmailSucceededCount,
    int EmailFailedCount);

public sealed record RoundResultHistoryResponse(
    Guid Id,
    Guid RoundResultId,
    RoundDecision PreviousDecision,
    RoundDecision NewDecision,
    string Reason,
    Guid ChangedByUserId,
    DateTime ChangedAtUtc);

public sealed record ConversionRateMetric(
    int Numerator,
    int Denominator,
    string DenominatorLabel,
    decimal? Percentage,
    string DisplayValue);

public sealed record CampaignStatisticsResponse(
    Guid CampaignId,
    string ClubName,
    string CampaignTitle,
    int TotalApplications,
    int Round1Passed,
    int Round1Failed,
    int Round1Pending,
    int InvitedCount,
    int ActiveBookedCount,
    int AttendedCount,
    int AbsentCount,
    int UnmarkedAttendanceCount,
    int Round2Passed,
    int Round2Failed,
    ConversionRateMetric Round1PassRate,
    ConversionRateMetric BookingRate,
    ConversionRateMetric AttendanceRate,
    ConversionRateMetric Round2PassRateFromRound1Passed,
    ConversionRateMetric OverallAcceptanceRate);
