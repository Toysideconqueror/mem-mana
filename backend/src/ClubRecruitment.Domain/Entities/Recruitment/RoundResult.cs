using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Enums;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Domain.Entities.Recruitment;

public sealed class RoundResult : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public ApplicantEntity? Application { get; set; }

    public Guid CampaignRoundId { get; set; }
    public CampaignRound? CampaignRound { get; set; }

    public RoundDecision Decision { get; set; } = RoundDecision.PENDING;
    public string? InternalNote { get; set; }

    public Guid DecidedByUserId { get; set; }
    public DateTime DecidedAtUtc { get; set; }

    public bool IsPublished { get; set; }
    public Guid? PublishedByUserId { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public string? EmailNotificationError { get; set; }
}
