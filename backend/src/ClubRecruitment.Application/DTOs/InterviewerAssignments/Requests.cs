using System.ComponentModel.DataAnnotations;

namespace ClubRecruitment.Application.DTOs.InterviewerAssignments;

public sealed record CreateInterviewerAssignmentRequest(
    [Required] Guid SlotId,
    [Required] Guid InterviewerUserId,
    Guid? ApplicationId = null);
