using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Recruitment;

public sealed class CampaignQuestion : BaseEntity
{
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign? Campaign { get; set; }

    public string Prompt { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CampaignQuestionType QuestionType { get; set; }
    public bool IsRequired { get; set; } = true;
    public int DisplayOrder { get; set; }
    public int? MaxLength { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<CampaignQuestionOption> Options { get; set; } = new List<CampaignQuestionOption>();
}

public sealed class CampaignQuestionOption : BaseEntity
{
    public Guid QuestionId { get; set; }
    public CampaignQuestion? Question { get; set; }

    public string Value { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
