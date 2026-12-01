using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Applications;

public sealed class ApplicationAnswer : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public Application? Application { get; set; }

    public Guid QuestionId { get; set; }
    public CampaignQuestion? Question { get; set; }

    public string QuestionPromptSnapshot { get; set; } = string.Empty;
    public CampaignQuestionType QuestionTypeSnapshot { get; set; }
    public bool IsRequiredSnapshot { get; set; }
    public int DisplayOrderSnapshot { get; set; }
    public string? AvailableOptionsSnapshotJson { get; set; }

    public string? AnswerText { get; set; }
    public string? SelectedOptionsSnapshotJson { get; set; }
}
