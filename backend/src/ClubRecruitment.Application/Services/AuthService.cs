using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Auth;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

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

    public async Task<AuthResponse> RegisterAsync(
        RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email ?? string.Empty);
        var atIndex = email.IndexOf('@');
        if (atIndex <= 0 || atIndex == email.Length - 1 || atIndex != email.LastIndexOf('@')
            || request.Password is null || request.Password.Length < 8
            || string.IsNullOrWhiteSpace(request.FullName))
        {
            throw new BadRequestException(
                "Valid email, password of at least 8 characters and name are required.");
        }

        EnsureMaxLength(email, 256, "Email");
        EnsureMaxLength(request.FullName.Trim(), 200, "FullName");
        EnsureMaxLength(request.StudentCode?.Trim(), 64, "StudentCode");
        EnsureMaxLength(request.Phone?.Trim(), 32, "Phone");

        if (await _dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            throw new ConflictException("Email is already registered.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            FullName = request.FullName.Trim(),
            StudentCode = request.StudentCode?.Trim(),
            Phone = request.Phone?.Trim(),
            Role = UserRole.Applicant,
            ClubId = null,
            CreatedAtUtc = DateTime.UtcNow
        };
        _dbContext.Users.Add(user);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique email index also protects registrations racing after the pre-check.
            throw new ConflictException("Email is already registered.");
        }

        return new AuthResponse(_jwtTokenGenerator.GenerateToken(user), ToSummary(user));
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = NormalizeEmail(request.Email ?? string.Empty);
        var user = await _dbContext.Users.AsNoTracking().Include(u => u.Club)
            .SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (user is null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        return new AuthResponse(_jwtTokenGenerator.GenerateToken(user), ToSummary(user));
    }

    public async Task<UserSummaryDto> GetMeAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated)
        {
            throw new UnauthorizedException("Authentication is required.");
        }

        var user = await _dbContext.Users.AsNoTracking().Include(u => u.Club)
            .SingleOrDefaultAsync(u => u.Id == _currentUser.UserId, cancellationToken)
            ?? throw new UnauthorizedException("User no longer exists.");
        return ToSummary(user);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static void EnsureMaxLength(string? value, int max, string field)
    {
        if (value is not null && value.Length > max)
        {
            throw new BadRequestException($"{field} must be at most {max} characters.");
        }
    }

    private static UserSummaryDto ToSummary(User user) => new(
        user.Id, user.Email, user.FullName, user.StudentCode, user.Phone,
        user.Role, user.ClubId, user.Club?.Name);
}
