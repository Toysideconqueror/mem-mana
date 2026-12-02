using ClubRecruitment.Application.DTOs.InterviewerAssignments;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IInterviewerAssignmentService
{
    Task<AssignmentDto> AssignAsync(Guid slotId, AssignInterviewerRequest request, CancellationToken cancellationToken = default);
    Task RemoveAsync(Guid slotId, Guid interviewerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AssignedSlotDto>> ListMineAsync(CancellationToken cancellationToken = default);
}
