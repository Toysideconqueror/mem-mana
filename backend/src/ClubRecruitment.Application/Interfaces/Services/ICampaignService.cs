using ClubRecruitment.Application.DTOs.Campaigns;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface ICampaignService
{
    Task<ManagedCampaignResponse> CreateDraftAsync(CreateCampaignRequest request, CancellationToken cancellationToken = default);
    Task<ManagedCampaignResponse> UpdateCampaignAsync(Guid campaignId, UpdateCampaignRequest request, CancellationToken cancellationToken = default);
    Task<ManagedCampaignResponse> PublishCampaignAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<ManagedCampaignResponse> CloseCampaignAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<ManagedCampaignResponse> CancelCampaignAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagedCampaignResponse>> GetManagedCampaignsAsync(Guid? clubId = null, CancellationToken cancellationToken = default);
    Task<ManagedCampaignResponse> GetManagedCampaignDetailAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PublicCampaignSummaryResponse>> GetPublicCampaignsAsync(Guid? clubId = null, CancellationToken cancellationToken = default);
    Task<PublicCampaignDetailResponse> GetPublicCampaignDetailAsync(Guid campaignId, CancellationToken cancellationToken = default);

    Task<CampaignQuestionResponse> CreateCampaignQuestionAsync(
        Guid campaignId,
        UpsertCampaignQuestionRequest request,
        CancellationToken cancellationToken = default);

    Task<CampaignQuestionResponse> UpdateCampaignQuestionAsync(
        Guid campaignId,
        Guid questionId,
        UpsertCampaignQuestionRequest request,
        CancellationToken cancellationToken = default);

    Task DeactivateCampaignQuestionAsync(
        Guid campaignId,
        Guid questionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CampaignQuestionResponse>> GetManagedCampaignQuestionsAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default);
}
