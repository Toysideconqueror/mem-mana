namespace ClubRecruitment.Application.DTOs.Clubs;

/// <summary>
/// POST /api/admin/clubs (SYSTEM_ADMIN). Slug is optional: when empty it is made from the name
/// ("CLB Lập trình" → "clb-lap-trinh"). Validated by <c>ClubService</c>.
/// </summary>
public sealed record CreateClubRequest(string? Name, string? Slug, string? Description, string? LogoUrl);
