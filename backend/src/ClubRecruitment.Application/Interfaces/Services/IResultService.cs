using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.DTOs.Results;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IResultService
{
    Task<ApplicationDto> DecideRound1Async(Guid applicationId, Round1DecisionRequest request, CancellationToken cancellationToken = default);
    Task<ApplicationDto> DecideFinalAsync(Guid applicationId, FinalDecisionRequest request, CancellationToken cancellationToken = default);
    Task<CampaignFunnelDto> GetCampaignFunnelAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<ApplicantResultDto> GetApplicantPublicResultAsync(Guid applicationId, CancellationToken cancellationToken = default);
}
