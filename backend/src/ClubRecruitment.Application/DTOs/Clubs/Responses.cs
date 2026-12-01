namespace ClubRecruitment.Application.DTOs.Clubs;

public sealed record ClubSummaryResponse(
    Guid Id,
    string Slug,
    string Name,
    string? ShortDescription,
    string? ContactEmail);

public sealed record ClubDetailResponse(
    Guid Id,
    string Slug,
    string Name,
    string? ShortDescription,
    string? Description,
    string? ContactEmail,
    DateTime CreatedAtUtc);
