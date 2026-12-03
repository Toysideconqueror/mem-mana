using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Domain.Entities.Slots;

namespace ClubRecruitment.Application.DTOs.Applications;

/// <summary>Returned to the applicant after submitting; no internal data.</summary>
public sealed record ApplicationSubmittedResponse(Guid Id, Guid CampaignId, DateTime SubmittedAt);

/// <summary>
/// What the applicant may see through their access link: their own submission and its public status.
/// Never scores, evaluator notes, decisions that are not published, or other applicants.
/// </summary>
public sealed record MyApplicationResponse(
    Guid ApplicationId,
    string FullName,
    string StudentId,
    Guid CampaignId,
    string CampaignTitle,
    string ClubName,
    DateTime SubmittedAt,
    ApplicantStatus Status,
    /// <summary>Set while invited to round 2: book or change a slot until then.</summary>
    DateTime? BookingDeadline,
    MyBookingSlotResponse? Booking);

/// <summary>The applicant's own booked slot (the Meet link is shown only to the applicant who booked it).</summary>
public sealed record MyBookingSlotResponse(
    Guid BookingId,
    Guid SlotId,
    DateTime StartAt,
    DateTime EndAt,
    SlotMode Mode,
    string? Location,
    string? MeetUrl);

/// <summary>Applicant-visible status, from published results only.</summary>
public enum ApplicantStatus
{
    /// <summary>Waiting for the round 1 result.</summary>
    Submitted,
    /// <summary>Round 1 published as FAIL.</summary>
    ScreeningFailed,
    /// <summary>Round 1 published as PASS: invited to book an interview slot.</summary>
    InterviewInvited,
    /// <summary>Has an ACTIVE interview booking, waiting for the final result.</summary>
    InterviewBooked,
    /// <summary>Round 2 published as PASS.</summary>
    Accepted,
    /// <summary>Round 2 published as FAIL.</summary>
    Rejected
}

/// <summary>
/// T8 staff list row. Screening/interview decisions are the internal ones (published or not); notes are only in
/// the detail view, and never for interviewers.
/// </summary>
public sealed record ApplicationSummaryResponse(
    Guid Id,
    Guid CampaignId,
    string FullName,
    string StudentId,
    string Major,
    string Semester,
    string Email,
    string PhoneNumber,
    string FacebookUrl,
    DateTime SubmittedAt,
    RoundDecision? ScreeningDecision,
    bool ScreeningPublished,
    bool Invited,
    Guid? BookedSlotId,
    DateTime? BookedSlotStartAt,
    RoundDecision? InterviewDecision,
    bool InterviewPublished);

/// <summary>T8 staff detail: the full form, consent record and round state.</summary>
public sealed record ApplicationDetailResponse(
    Guid Id,
    Guid CampaignId,
    string CampaignTitle,
    Guid ClubId,
    string ClubName,
    string FullName,
    string StudentId,
    string Major,
    string Semester,
    string Email,
    string PhoneNumber,
    string FacebookUrl,
    string ConsentVersion,
    string ConsentText,
    DateTime ConsentedAt,
    DateTime SubmittedAt,
    RoundDecision? ScreeningDecision,
    /// <summary>Internal note; null for INTERVIEWER callers.</summary>
    string? ScreeningNote,
    bool ScreeningPublished,
    DateTime? BookingDeadline,
    ApplicationBookingResponse? Booking,
    RoundDecision? InterviewDecision,
    /// <summary>Internal note; null for INTERVIEWER callers.</summary>
    string? InterviewNote,
    bool InterviewPublished);

public sealed record ApplicationBookingResponse(
    Guid BookingId,
    Guid SlotId,
    DateTime StartAt,
    DateTime EndAt,
    SlotMode Mode,
    string? Location,
    string? MeetUrl);
