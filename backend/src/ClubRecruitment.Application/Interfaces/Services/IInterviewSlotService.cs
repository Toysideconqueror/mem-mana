using ClubRecruitment.Application.DTOs.InterviewSlots;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IInterviewSlotService
{
    Task<IReadOnlyList<InterviewSlotDto>> ListByCampaignAsync(Guid campaignId, int? roundNumber = null, CancellationToken cancellationToken = default);
    Task<InterviewSlotDto> CreateAsync(Guid campaignId, CreateInterviewSlotRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid slotId, CancellationToken cancellationToken = default);
}
