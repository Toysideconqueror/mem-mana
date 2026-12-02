using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class ApplicationService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IApplicationService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<ApplicationDto> CreateAsync(CreateApplicationRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");

    public Task<IReadOnlyList<ApplicationDto>> ListMineAsync(CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");

    public Task<ApplicationDto> GetByIdAsync(Guid applicationId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");

    public Task<IReadOnlyList<ApplicationDto>> ListByCampaignAsync(Guid campaignId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");

    public Task<ApplicationDto> SetRound1EligibilityAsync(Guid applicationId, Round1EligibilityRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 4).");
}
