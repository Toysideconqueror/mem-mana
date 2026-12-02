using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.InterviewSlots;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class InterviewSlotService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IInterviewSlotService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<IReadOnlyList<InterviewSlotDto>> ListByCampaignAsync(Guid campaignId, int? roundNumber = null, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");

    public Task<InterviewSlotDto> CreateAsync(Guid campaignId, CreateInterviewSlotRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");

    public Task DeleteAsync(Guid slotId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");
}
