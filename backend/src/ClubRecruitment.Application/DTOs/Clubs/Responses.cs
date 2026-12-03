using ClubRecruitment.Domain.Entities.Clubs;

namespace ClubRecruitment.Application.DTOs.Clubs;

/// <summary>Public club information only: no staff Gmail, campaigns' internal data or notes.</summary>
public sealed record PublicClubResponse(Guid Id, string Slug, string Name, string? Description, string? LogoUrl);
