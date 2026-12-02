using ClubRecruitment.Application.DTOs.Auth;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<UserSummaryDto> GetMeAsync(CancellationToken cancellationToken = default);
}
