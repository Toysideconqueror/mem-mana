namespace ClubRecruitment.Application.DTOs.Applications;

public sealed record CreateApplicationRequest(
    Guid CampaignId,
    string Motivation,
    string? PortfolioUrl);

public sealed record Round1EligibilityRequest(
    bool Approve);
