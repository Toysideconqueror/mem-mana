using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Auth;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class AuthService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser,
    IJwtTokenGenerator jwtTokenGenerator,
    IPasswordHasher passwordHasher) : IAuthService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;
    private readonly IJwtTokenGenerator _jwtTokenGenerator = jwtTokenGenerator;
    private readonly IPasswordHasher _passwordHasher = passwordHasher;

    public Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");

    public Task<UserSummaryDto> GetMeAsync(CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to Duy (Task 3).");
}
