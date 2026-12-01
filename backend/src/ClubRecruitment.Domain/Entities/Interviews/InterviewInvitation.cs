using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Domain.Entities.Interviews;

public sealed class InterviewInvitation : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public ApplicantEntity? Application { get; set; }

    public Guid CampaignId { get; set; }
    public RecruitmentCampaign? Campaign { get; set; }

    public DateTime BookingDeadlineUtc { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.ACTIVE;

    public Guid InvitedByUserId { get; set; }
    public DateTime InvitedAtUtc { get; set; }

    public bool EmailSent { get; set; }
    public string? EmailError { get; set; }
}
