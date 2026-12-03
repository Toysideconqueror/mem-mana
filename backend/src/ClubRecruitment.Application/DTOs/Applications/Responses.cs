using ClubRecruitment.Domain.Entities.Applications;

namespace ClubRecruitment.Application.DTOs.Applications;

/// <summary>Returned to the applicant after submitting; no internal data.</summary>
public sealed record ApplicationSubmittedResponse(Guid Id, Guid CampaignId, DateTime SubmittedAt);

/// <summary>
/// What the applicant may see through their access link: their own submission and its public status.
/// Never scores, evaluator notes, internal decisions that are not published, or other applicants.
/// </summary>
public sealed record MyApplicationResponse(
    Guid ApplicationId,
    string FullName,
    string StudentId,
    Guid CampaignId,
    string CampaignTitle,
    string ClubName,
    DateTime SubmittedAt,
    ApplicantStatus Status);

/// <summary>Applicant-visible status; later tasks add the published round results and bookings.</summary>
public enum ApplicantStatus
{
    Submitted
}
