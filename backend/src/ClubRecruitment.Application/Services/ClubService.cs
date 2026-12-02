using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class ClubService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IClubService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<IReadOnlyList<ClubDto>> ListAsync(CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<ClubDto> GetByIdAsync(Guid clubId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<ClubDto> CreateAsync(CreateClubRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<ClubDto> UpdateAsync(Guid clubId, UpdateClubRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");
}
