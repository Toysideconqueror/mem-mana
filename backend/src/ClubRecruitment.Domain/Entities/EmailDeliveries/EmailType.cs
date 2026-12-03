using ClubRecruitment.Domain.Entities.Screening;

namespace ClubRecruitment.Domain.Entities.EmailDeliveries;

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
