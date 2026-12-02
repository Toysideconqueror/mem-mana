using ClubRecruitment.Application.DTOs.Clubs;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IClubService
{
    Task<IReadOnlyList<ClubDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<ClubDto> GetByIdAsync(Guid clubId, CancellationToken cancellationToken = default);
    Task<ClubDto> CreateAsync(CreateClubRequest request, CancellationToken cancellationToken = default);
    Task<ClubDto> UpdateAsync(Guid clubId, UpdateClubRequest request, CancellationToken cancellationToken = default);
}
