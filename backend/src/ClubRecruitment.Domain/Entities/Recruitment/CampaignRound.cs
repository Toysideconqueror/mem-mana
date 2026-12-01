using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Recruitment;

public sealed class CampaignRound : BaseEntity
{
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign? Campaign { get; set; }

    public CampaignRoundType RoundType { get; set; }
    public int RoundOrder { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
}
