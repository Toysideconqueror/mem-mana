using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class EvaluationService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IEvaluationService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<EvaluationPrivateDto> SubmitAsync(SubmitEvaluationRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Hưng (Task 6).");

    public Task<IReadOnlyList<EvaluationPrivateDto>> ListByApplicationAsync(Guid applicationId, int? roundNumber = null, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Hưng (Task 6).");

    public Task<IReadOnlyList<EvaluationSummaryRowDto>> ListByCampaignAsync(Guid campaignId, int? roundNumber = null, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Hưng (Task 6).");
}
