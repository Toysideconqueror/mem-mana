using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Applications;

public sealed record ApplicationDto(
    Guid Id,
    Guid CampaignId,
    string CampaignTitle,
    Guid ClubId,
    string ClubName,
    Guid ApplicantId,
    string ApplicantName,
    string ApplicantEmail,
    string? StudentCode,
    string Motivation,
    string? PortfolioUrl,
    ApplicationStatus Status,
    DateTime CreatedAtUtc);
