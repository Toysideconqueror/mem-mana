using ClubRecruitment.Application.DTOs.Evaluations;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IEvaluationService
{
    Task<EvaluationPrivateDto> SubmitAsync(SubmitEvaluationRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvaluationPrivateDto>> ListByApplicationAsync(Guid applicationId, int? roundNumber = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvaluationSummaryRowDto>> ListByCampaignAsync(Guid campaignId, int? roundNumber = null, CancellationToken cancellationToken = default);
}
