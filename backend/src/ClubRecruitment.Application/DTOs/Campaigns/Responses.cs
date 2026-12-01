using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Campaigns;

public sealed record CampaignRoundResponse(
    Guid Id,
    CampaignRoundType RoundType,
    int RoundOrder,
    string Title,
    string? Description);

public sealed record CampaignQuestionOptionResponse(
    Guid Id,
    string Value,
    string Label,
    int DisplayOrder);

public sealed record CampaignQuestionResponse(
    Guid Id,
    Guid CampaignId,
    string Prompt,
    string? Description,
    CampaignQuestionType QuestionType,
    bool IsRequired,
    int DisplayOrder,
    int? MaxLength,
    bool IsActive,
    IReadOnlyList<CampaignQuestionOptionResponse> Options);

public sealed record ManagedCampaignResponse(
    Guid Id,
    Guid ClubId,
    string ClubName,
    string Title,
    string? Description,
    string? Requirements,
    DateTime OpenAtUtc,
    DateTime CloseAtUtc,
    CampaignStatus Status,
    string TermsVersion,
    DateTime CreatedAtUtc,
    DateTime? PublishedAtUtc,
    DateTime? ClosedAtUtc,
    DateTime? CancelledAtUtc,
    IReadOnlyList<CampaignRoundResponse> Rounds,
    IReadOnlyList<CampaignQuestionResponse> Questions);

public sealed record PublicCampaignSummaryResponse(
    Guid Id,
    Guid ClubId,
    string ClubSlug,
    string ClubName,
    string Title,
    string? Description,
    DateTime OpenAtUtc,
    DateTime CloseAtUtc,
    bool IsAcceptingApplications);

public sealed record PublicCampaignDetailResponse(
    Guid Id,
    Guid ClubId,
    string ClubSlug,
    string ClubName,
    string Title,
    string? Description,
    string? Requirements,
    DateTime OpenAtUtc,
    DateTime CloseAtUtc,
    bool IsAcceptingApplications,
    string TermsVersion,
    string RequiredConfirmationText,
    IReadOnlyList<CampaignRoundResponse> Rounds,
    IReadOnlyList<CampaignQuestionResponse> Questions);
