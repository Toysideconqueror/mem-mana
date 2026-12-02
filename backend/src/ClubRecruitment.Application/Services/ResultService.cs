using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.DTOs.Results;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class ResultService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IResultService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<ApplicationDto> DecideRound1Async(Guid applicationId, Round1DecisionRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Hưng (Task 6).");

    public Task<ApplicationDto> DecideFinalAsync(Guid applicationId, FinalDecisionRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Hưng (Task 6).");

    public Task<CampaignFunnelDto> GetCampaignFunnelAsync(Guid campaignId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Hưng (Task 6).");

    public Task<ApplicantResultDto> GetApplicantPublicResultAsync(Guid applicationId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Hưng (Task 6).");
}
