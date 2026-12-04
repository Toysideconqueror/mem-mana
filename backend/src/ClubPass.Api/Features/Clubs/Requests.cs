namespace ClubPass.Api.Features.Clubs;

/// <summary>
/// POST /api/admin/clubs (SYSTEM_ADMIN). Slug is optional: when empty it is made from the name
/// ("CLB Lập trình" → "clb-lap-trinh"). Validated by <see cref="ClubService"/>.
/// </summary>
public sealed record CreateClubRequest(string? Name, string? Slug, string? Description, string? LogoUrl);
