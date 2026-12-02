using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Results;

public sealed record ApplicantResultDto(
    Guid ApplicationId,
    Guid CampaignId,
    string CampaignTitle,
    ApplicationStatus Status,
    string Round1Outcome,
    string Round2Outcome,
    string FinalDecision);

public sealed record CampaignFunnelDto(
    Guid CampaignId,
    string CampaignTitle,
    int TotalSubmitted,
    int ApprovedForRound1,
    int Round1Booked,
    int Round1Passed,
    int Round1Failed,
    int Round2Booked,
    int Accepted,
    int Rejected);
