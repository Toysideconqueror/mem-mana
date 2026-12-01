using ClubRecruitment.Application.DTOs.InterviewSlots;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IInterviewSlotService
{
    Task<InterviewSlotResponse> CreateSlotAsync(CreateInterviewSlotRequest request, CancellationToken cancellationToken = default);
    Task<InterviewSlotResponse> UpdateSlotAsync(Guid slotId, UpdateInterviewSlotRequest request, CancellationToken cancellationToken = default);
    Task<InterviewSlotResponse> CancelSlotAsync(Guid slotId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InterviewSlotResponse>> GetCampaignSlotsAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AvailableSlotForApplicantResponse>> GetAvailableSlotsByTokenAsync(string rawToken, CancellationToken cancellationToken = default);
}
