namespace ClubRecruitment.Application.DTOs.Clubs;

public sealed record CreateClubRequest(
    string Name,
    string? Slug,
    string Description);

public sealed record UpdateClubRequest(
    string Name,
    string? Slug,
    string Description,
    bool IsActive);
