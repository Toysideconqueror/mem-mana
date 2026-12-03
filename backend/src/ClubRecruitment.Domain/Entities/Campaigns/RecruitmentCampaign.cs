using ClubRecruitment.Domain.Entities.Clubs;

namespace ClubRecruitment.Domain.Entities.Campaigns;

// Schema only (created early in P0 so nobody waits on it). The campaign API is T6 (Duy).

public enum CampaignStatus
{
    Draft,
    Published,
    Closed,
    Cancelled
}

public enum RoundType
{
    Screening,
    Interview
}

public sealed class RecruitmentCampaign
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Club Club { get; set; } = null!;
    public required string Title { get; set; }
    public string? Description { get; set; }
    public CampaignStatus Status { get; set; } = CampaignStatus.Draft;
    public DateTime OpenAt { get; set; }
    public DateTime CloseAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<CampaignRound> Rounds { get; set; } = [];
}

/// <summary>Every campaign has exactly two rounds: SCREENING (order 1) and INTERVIEW (order 2).</summary>
public sealed class CampaignRound
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign Campaign { get; set; } = null!;
    public RoundType RoundType { get; set; }
    public int Order { get; set; }
    public required string Name { get; set; }
}
