using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Recruitment;

public sealed class RecruitmentCampaign : BaseEntity
{
    public Guid ClubId { get; set; }
    public Club? Club { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Requirements { get; set; }

    public DateTime OpenAtUtc { get; set; }
    public DateTime CloseAtUtc { get; set; }

    public CampaignStatus Status { get; set; } = CampaignStatus.DRAFT;
    public string TermsVersion { get; set; } = "v1";

    public Guid CreatedByUserId { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    public ICollection<CampaignRound> Rounds { get; set; } = new List<CampaignRound>();
    public ICollection<CampaignQuestion> Questions { get; set; } = new List<CampaignQuestion>();
}
