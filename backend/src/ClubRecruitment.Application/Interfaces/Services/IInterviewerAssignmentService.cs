using ClubRecruitment.Application.DTOs.InterviewerAssignments;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IInterviewerAssignmentService
{
    Task<InterviewerAssignmentResponse> AssignInterviewerAsync(
        CreateInterviewerAssignmentRequest request,
        CancellationToken cancellationToken = default);

    Task RevokeAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InterviewerAssignmentResponse>> GetMyScheduleAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InterviewerAssignmentResponse>> GetSlotAssignmentsAsync(
        Guid slotId,
        CancellationToken cancellationToken = default);
}
