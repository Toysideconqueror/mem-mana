using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Recruitment;

public sealed class Campaign : BaseEntity
{
    public Guid ClubId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public CampaignStatus Status { get; set; } = CampaignStatus.Draft;
    public DateTime ApplicationDeadlineUtc { get; set; }
    public string Round1Title { get; set; } = "Phỏng vấn Vòng 1";
    public string Round2Title { get; set; } = "Phỏng vấn Vòng 2";

    public Club Club { get; set; } = null!;
    public ICollection<Application> Applications { get; set; } = [];
    public ICollection<InterviewSlot> InterviewSlots { get; set; } = [];
}
