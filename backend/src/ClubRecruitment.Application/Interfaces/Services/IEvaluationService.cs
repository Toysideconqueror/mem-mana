using ClubRecruitment.Application.DTOs.Evaluations;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IEvaluationService
{
    Task<EvaluationCriterionResponse> CreateCriterionAsync(
        Guid campaignId,
        CreateEvaluationCriterionRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EvaluationCriterionResponse>> GetCampaignCriteriaAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default);

    Task<InterviewEvaluationResponse> SaveEvaluationAsync(
        UpsertEvaluationRequest request,
        CancellationToken cancellationToken = default);

    Task<InterviewEvaluationResponse> UpdateEvaluationByIdAsync(
        Guid evaluationId,
        UpdateEvaluationRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InterviewEvaluationResponse>> GetApplicationEvaluationsAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);

    Task<EvaluationViewPermissionResponse> GrantViewPermissionAsync(
        GrantEvaluationViewPermissionRequest request,
        CancellationToken cancellationToken = default);

    Task RevokeViewPermissionAsync(
        Guid viewPermissionId,
        CancellationToken cancellationToken = default);

    Task<string> ExportCampaignEvaluationsCsvAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default);
}
