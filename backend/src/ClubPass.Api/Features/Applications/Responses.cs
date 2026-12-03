namespace ClubPass.Api.Features.Applications;

/// <summary>Returned to the applicant after submitting; no internal data.</summary>
public sealed record ApplicationSubmittedResponse(Guid Id, Guid CampaignId, DateTime SubmittedAt);
