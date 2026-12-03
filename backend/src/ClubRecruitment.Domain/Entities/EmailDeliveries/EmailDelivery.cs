using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;

namespace ClubRecruitment.Domain.Entities.EmailDeliveries;

public enum EmailDeliveryStatus
{
    /// <summary>Claimed by one sender, the provider call is in progress.</summary>
    Sending,
    Sent,
    Failed
}

/// <summary>
/// T19: one row per business email (unique IdempotencyKey), so a repeat or a retry never sends it twice.
/// The body is stored encrypted: it can hold an applicant's private status link.
/// </summary>
public sealed class EmailDelivery
{
    public Guid Id { get; set; }
    public EmailType Type { get; set; }
    public required string IdempotencyKey { get; set; }
    public required string ToEmail { get; set; }
    public required string Subject { get; set; }
    public required string ProtectedBody { get; set; }
    public EmailDeliveryStatus Status { get; set; } = EmailDeliveryStatus.Sending;
    public int AttemptCount { get; set; } = 1;
    public string? LastError { get; set; }
    public Guid? ApplicationId { get; set; }
    public Application? Application { get; set; }
    public Guid? ClubId { get; set; }
    public Club? Club { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}
