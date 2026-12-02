using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface ICampaignService
{
    Task<IReadOnlyList<CampaignDto>> ListAsync(Guid? clubId = null, CampaignStatus? status = null, CancellationToken cancellationToken = default);
    Task<CampaignDto> GetByIdAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<CampaignDto> CreateAsync(CreateCampaignRequest request, CancellationToken cancellationToken = default);
    Task<CampaignDto> UpdateAsync(Guid campaignId, UpdateCampaignRequest request, CancellationToken cancellationToken = default);
    Task<CampaignDto> UpdateStatusAsync(Guid campaignId, UpdateCampaignStatusRequest request, CancellationToken cancellationToken = default);
}
