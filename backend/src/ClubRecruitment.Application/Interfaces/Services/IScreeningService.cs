using ClubRecruitment.Application.DTOs.Screening;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IScreeningService
{
    Task<ScreeningResultResponse> RecordScreeningDecisionAsync(
        Guid applicationId,
        RecordScreeningDecisionRequest request,
        CancellationToken cancellationToken = default);

    Task<PublishScreeningSummaryResponse> PublishScreeningResultsAsync(
        Guid campaignId,
        PublishScreeningResultsRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScreeningResultResponse>> GetCampaignScreeningResultsAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default);
}
