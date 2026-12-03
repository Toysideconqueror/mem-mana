using ClubRecruitment.Domain.Entities.Campaigns;

namespace ClubRecruitment.Application.DTOs.Campaigns;

public sealed record CampaignRoundResponse(RoundType RoundType, int Order, string Name);

/// <summary>Staff view. Status: DRAFT, PUBLISHED, CLOSED, CANCELLED.</summary>
public sealed record CampaignResponse(
    Guid Id,
    Guid ClubId,
    string ClubName,
    string Title,
    string? Description,
    CampaignStatus Status,
    DateTime OpenAt,
    DateTime CloseAt,
    bool IsAcceptingApplications,
    List<CampaignRoundResponse> Rounds,
    int ApplicationCount,
    string? CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary>Anonymous view: no staff emails, counts, applications or internal notes.</summary>
public sealed record PublicCampaignResponse(
    Guid Id,
    Guid ClubId,
    string ClubName,
    string ClubSlug,
    string Title,
    string? Description,
    CampaignStatus Status,
    DateTime OpenAt,
    DateTime CloseAt,
    bool IsAcceptingApplications,
    List<CampaignRoundResponse> Rounds);
