using ClubRecruitment.Application.DTOs.Applications;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IApplicationService
{
    Task<SubmitApplicationResponse> SubmitApplicationAsync(SubmitApplicationRequest request, CancellationToken cancellationToken = default);
    Task<LookupApplicationStatusResponse> LookupApplicationByTokenAsync(string rawToken, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagedApplicationResponse>> GetCampaignApplicationsAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<ManagedApplicationResponse> GetManagedApplicationByIdAsync(Guid applicationId, CancellationToken cancellationToken = default);
}
