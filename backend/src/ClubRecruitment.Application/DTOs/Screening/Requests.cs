using ClubRecruitment.Domain.Entities.Screening;

namespace ClubRecruitment.Application.DTOs.Screening;

/// <summary>PUT /api/applications/{id}/screening-result. Decision: PENDING, PASS or FAIL. Note is internal.</summary>
public sealed record SaveScreeningResultRequest(string? Decision, string? Note);

/// <summary>POST /api/campaigns/{id}/screening/publish. Applicants who pass may book a slot until this time.</summary>
public sealed record PublishScreeningRequest(DateTime? BookingDeadline);
