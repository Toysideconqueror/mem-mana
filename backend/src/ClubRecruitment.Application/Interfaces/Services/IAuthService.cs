using ClubRecruitment.Application.DTOs.Auth;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IAuthService
{
    Task<GoogleLoginResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken cancellationToken = default);
    Task<CurrentStaffResponse> GetCurrentUserAsync(CancellationToken cancellationToken = default);
}
