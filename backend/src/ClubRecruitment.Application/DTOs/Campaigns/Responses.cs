using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Campaigns;

public sealed record CampaignDto(
    Guid Id,
    Guid ClubId,
    string ClubName,
    string Title,
    string Description,
    CampaignStatus Status,
    DateTime ApplicationDeadlineUtc,
    string Round1Title,
    string Round2Title,
    int ApplicationCount,
    DateTime CreatedAtUtc);
