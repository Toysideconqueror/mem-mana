using ClubRecruitment.Domain.Entities.Screening;

namespace ClubRecruitment.Application.DTOs.InterviewResults;

/// <summary>
/// PUT /api/applications/{id}/interview-result. Decision: PENDING, PASS or FAIL; Note is internal. Before the round
/// is published CLUB_MANAGER or RECRUITER may save; afterwards only CLUB_MANAGER, Reason is required and the
/// change is logged in RoundResultHistory (and the applicant gets the updated result email).
/// </summary>
public sealed record SaveInterviewResultRequest(string? Decision, string? Note, string? Reason);
