using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Campaigns;

public sealed record CreateCampaignRequest(
    Guid? ClubId,
    string Title,
    string Description,
    DateTime ApplicationDeadlineUtc,
    string Round1Title,
    string Round2Title);

public sealed record UpdateCampaignRequest(
    string Title,
    string Description,
    DateTime ApplicationDeadlineUtc,
    string Round1Title,
    string Round2Title);

public sealed record UpdateCampaignStatusRequest(
    CampaignStatus Status);
