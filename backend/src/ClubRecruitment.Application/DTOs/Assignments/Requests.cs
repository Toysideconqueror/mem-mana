namespace ClubRecruitment.Application.DTOs.Assignments;

/// <summary>POST /api/slots/{id}/assignments: an ACTIVE INTERVIEWER permission of the slot's club.</summary>
public sealed record AssignInterviewerRequest(Guid? PermissionId);
