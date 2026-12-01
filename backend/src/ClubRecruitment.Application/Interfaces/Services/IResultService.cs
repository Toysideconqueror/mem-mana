using ClubRecruitment.Application.DTOs.Results;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IResultService
{
    Task<IReadOnlyList<Round2CandidateAggregationResponse>> GetRound2AggregationAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default);

    Task<RoundResultDetailResponse> RecordRound2DecisionAsync(
        Guid applicationId,
        RecordRound2DecisionRequest request,
        CancellationToken cancellationToken = default);

    Task<PublishRound2SummaryResponse> PublishRound2ResultsAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default);

    Task<RoundResultDetailResponse> OverridePublishedResultAsync(
        Guid roundResultId,
        OverridePublishedResultRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RoundResultHistoryResponse>> GetRoundResultHistoryAsync(
        Guid roundResultId,
        CancellationToken cancellationToken = default);

    Task<CampaignStatisticsResponse> GetCampaignStatisticsAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default);
}
