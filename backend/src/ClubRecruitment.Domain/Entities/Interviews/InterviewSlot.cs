using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class InterviewSlot : BaseEntity
{
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign? Campaign { get; set; }

    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }

    public InterviewMode Mode { get; set; }
    public string LocationOrLink { get; set; } = string.Empty;
    public int Capacity { get; set; }

    public InterviewSlotStatus Status { get; set; } = InterviewSlotStatus.OPEN;
    public Guid CreatedByUserId { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
}
