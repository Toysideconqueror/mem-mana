using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Recruitment;

namespace ClubRecruitment.Domain.Entities.Evaluations;

public sealed class EvaluationCriterion : BaseEntity
{
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign? Campaign { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal MinScore { get; set; }
    public decimal MaxScore { get; set; }
    public decimal Weight { get; set; } = 1m;
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
