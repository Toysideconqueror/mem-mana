using ClubRecruitment.Application.DTOs.Clubs;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IClubService
{
    Task<IReadOnlyList<ClubSummaryResponse>> GetPublicClubsAsync(CancellationToken cancellationToken = default);
    Task<ClubDetailResponse> GetPublicClubByIdAsync(Guid clubId, CancellationToken cancellationToken = default);
    Task<ClubDetailResponse> CreateClubAsync(CreateClubRequest request, CancellationToken cancellationToken = default);
    Task<ClubDetailResponse> UpdateClubAsync(Guid clubId, UpdateClubRequest request, CancellationToken cancellationToken = default);
}
