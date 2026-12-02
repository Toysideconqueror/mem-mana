using ClubRecruitment.Application.DTOs.Applications;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IApplicationService
{
    Task<ApplicationDto> CreateAsync(CreateApplicationRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApplicationDto>> ListMineAsync(CancellationToken cancellationToken = default);
    Task<ApplicationDto> GetByIdAsync(Guid applicationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApplicationDto>> ListByCampaignAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<ApplicationDto> SetRound1EligibilityAsync(Guid applicationId, Round1EligibilityRequest request, CancellationToken cancellationToken = default);
}
