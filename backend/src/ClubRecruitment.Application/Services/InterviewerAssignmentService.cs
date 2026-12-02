using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.InterviewerAssignments;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class InterviewerAssignmentService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IInterviewerAssignmentService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<AssignmentDto> AssignAsync(Guid slotId, AssignInterviewerRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");

    public Task RemoveAsync(Guid slotId, Guid interviewerId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");

    public Task<IReadOnlyList<AssignedSlotDto>> ListMineAsync(CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");
}
