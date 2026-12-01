using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Enums;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Domain.Entities.Recruitment;

public sealed class EmailDelivery : BaseEntity
{
    public Guid ClubId { get; set; }
    public Club? Club { get; set; }

    public Guid ApplicationId { get; set; }
    public ApplicantEntity? Application { get; set; }

    public string RecipientEmail { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// Stores body template without raw lookup tokens (uses {{LOOKUP_URL}} placeholder when applicable).
    /// </summary>
    public string SafeBodyTemplate { get; set; } = string.Empty;

    public EmailTemplateType TemplateType { get; set; }
    public EmailDeliveryStatus Status { get; set; } = EmailDeliveryStatus.PENDING;

    public string DeduplicationKey { get; set; } = string.Empty;
    public int AttemptCount { get; set; }
    public DateTime? LastAttemptAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? LastError { get; set; }
}
