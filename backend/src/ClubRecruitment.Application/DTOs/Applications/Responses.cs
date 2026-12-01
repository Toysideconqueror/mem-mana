using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Applications;

public sealed record SubmitApplicationResponse(
    Guid ApplicationId,
    Guid CampaignId,
    string ClubName,
    string CampaignTitle,
    DateTime SubmittedAtUtc,
    bool ConfirmationEmailSent,
    string Message);

public sealed record ApplicantBookingSummary(
    Guid BookingId,
    Guid SlotId,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    string Mode,
    string LocationOrLink);

public sealed record LookupApplicationStatusResponse(
    string ClubName,
    string CampaignTitle,
    string ApplicantFullName,
    DateTime SubmittedAtUtc,
    string CurrentStage,
    string? ScreeningDecision,
    string? FinalDecision,
    bool CanBookInterview,
    DateTime? BookingDeadlineUtc,
    ApplicantBookingSummary? ActiveBooking);

public sealed record ApplicationAnswerOptionSnapshot(
    string Value,
    string Label);

public sealed record ApplicationAnswerResponse(
    Guid QuestionId,
    string QuestionPrompt,
    CampaignQuestionType QuestionType,
    bool IsRequired,
    int DisplayOrder,
    string? AnswerText,
    IReadOnlyList<ApplicationAnswerOptionSnapshot> SelectedOptions,
    IReadOnlyList<ApplicationAnswerOptionSnapshot> AvailableOptionsAtSubmission);

public sealed record ManagedApplicationResponse(
    Guid Id,
    Guid CampaignId,
    string FullName,
    string StudentCode,
    string Major,
    string Semester,
    string Email,
    string PhoneNumber,
    string FacebookUrl,
    string AcceptedTermsText,
    string TermsVersion,
    DateTime AcceptedTermsAtUtc,
    DateTime SubmittedAtUtc,
    IReadOnlyList<ApplicationAnswerResponse> Answers);
