namespace ClubRecruitment.Application.DTOs.Campaigns;

/// <summary>POST /api/clubs/{id}/campaigns and PUT /api/campaigns/{id} (full replace).</summary>
public sealed record CampaignRequest(string? Title, string? Description, DateTime? OpenAt, DateTime? CloseAt);
