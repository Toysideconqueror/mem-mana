using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.Services;

public sealed class CampaignService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : ICampaignService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<IReadOnlyList<CampaignDto>> ListAsync(Guid? clubId = null, CampaignStatus? status = null, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<CampaignDto> GetByIdAsync(Guid campaignId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<CampaignDto> CreateAsync(CreateCampaignRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<CampaignDto> UpdateAsync(Guid campaignId, UpdateCampaignRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<CampaignDto> UpdateStatusAsync(Guid campaignId, UpdateCampaignStatusRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");
}
