using ClubRecruitment.Domain.Entities.Clubs;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Domain.Entities.Email;

/// <summary>The five automatic emails of the recruitment flow.</summary>
public enum EmailType
{
    /// <summary>T8: application received, with the status link.</summary>
    ApplicationReceived,
    /// <summary>T11: passed round 1, invited to pick an interview slot.</summary>
    InterviewInvitation,
    /// <summary>T11: did not pass round 1.</summary>
    ScreeningFailed,
    /// <summary>T14/T15: interview slot booked or changed.</summary>
    BookingConfirmed,
    /// <summary>T18: final (round 2) result.</summary>
    FinalResult
}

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
    public ApplicationEntity? Application { get; set; }
    public Guid? ClubId { get; set; }
    public Club? Club { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}
