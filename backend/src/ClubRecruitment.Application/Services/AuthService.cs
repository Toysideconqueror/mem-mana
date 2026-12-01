using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Auth;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class AuthService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext,
    IGoogleTokenVerifier? googleTokenVerifier = null,
    IJwtTokenGenerator? jwtTokenGenerator = null,
    IEnumerable<string>? bootstrapSystemAdminEmails = null) : IAuthService
{
    public async Task<GoogleLoginResponse> LoginWithGoogleAsync(
        GoogleLoginRequest request,
        CancellationToken cancellationToken = default)
    {
        if (googleTokenVerifier is null || jwtTokenGenerator is null)
        {
            throw new BadRequestException("Google authentication infrastructure is not configured.", "GOOGLE_AUTH_NOT_CONFIGURED");
        }

        var verified = await googleTokenVerifier.VerifyIdTokenAsync(request.IdToken, cancellationToken);
        if (!verified.EmailVerified || string.IsNullOrWhiteSpace(verified.Email))
        {
            throw new UnauthorizedException("Google email is not verified.", "GOOGLE_EMAIL_UNVERIFIED");
        }

        var normalizedEmail = StaffPermissionGuard.NormalizeEmail(verified.Email);
        var isBootstrapAdmin = (bootstrapSystemAdminEmails ?? [])
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(StaffPermissionGuard.NormalizeEmail)
            .Contains(normalizedEmail, StringComparer.Ordinal);

        var existingUser = await dbContext.Users
            .FirstOrDefaultAsync(
                u => u.GoogleSubjectId == verified.Subject || u.NormalizedEmail == normalizedEmail,
                cancellationToken);

        if (existingUser is { IsActive: false })
        {
            throw new ForbiddenException("Staff account is inactive.", "STAFF_ACCOUNT_INACTIVE");
        }

        var activePermissions = await dbContext.ClubUserPermissions
            .Where(p => p.NormalizedEmail == normalizedEmail && p.Status == ClubPermissionStatus.ACTIVE)
            .ToListAsync(cancellationToken);

        var isSystemAdmin = isBootstrapAdmin || (existingUser?.IsSystemAdmin ?? false);
        if (!isSystemAdmin && activePermissions.Count == 0)
        {
            throw new ForbiddenException(
                "This Google account has not been granted access or its permissions were revoked.",
                "GOOGLE_EMAIL_NOT_AUTHORIZED");
        }

        var utcNow = DateTime.UtcNow;
        if (existingUser is null)
        {
            existingUser = new AppUser
            {
                Id = Guid.NewGuid(),
                Email = verified.Email.Trim().ToLowerInvariant(),
                NormalizedEmail = normalizedEmail,
                UserName = verified.Email.Trim().ToLowerInvariant(),
                NormalizedUserName = normalizedEmail,
                EmailConfirmed = true,
                FullName = string.IsNullOrWhiteSpace(verified.FullName) ? verified.Email.Trim() : verified.FullName.Trim(),
                GoogleSubjectId = verified.Subject,
                IsSystemAdmin = isSystemAdmin,
                IsActive = true,
                SecurityStamp = Guid.NewGuid().ToString(),
                ConcurrencyStamp = Guid.NewGuid().ToString(),
                CreatedAtUtc = utcNow,
                LastLoginAtUtc = utcNow
            };
            dbContext.Users.Add(existingUser);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(existingUser.GoogleSubjectId) && existingUser.GoogleSubjectId != verified.Subject)
            {
                throw new ForbiddenException("Google subject mismatch for this staff account.", "GOOGLE_SUBJECT_MISMATCH");
            }

            existingUser.GoogleSubjectId = verified.Subject;
            existingUser.FullName = string.IsNullOrWhiteSpace(verified.FullName) ? existingUser.FullName : verified.FullName.Trim();
            existingUser.IsSystemAdmin = isSystemAdmin;
            existingUser.LastLoginAtUtc = utcNow;
        }

        foreach (var permission in activePermissions.Where(p => p.UserId != existingUser.Id))
        {
            permission.UserId = existingUser.Id;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var (accessToken, expiresAtUtc) = jwtTokenGenerator.GenerateStaffToken(existingUser);
        var currentStaff = await BuildStaffResponseAsync(existingUser, cancellationToken);

        return new GoogleLoginResponse(accessToken, expiresAtUtc, currentStaff);
    }

    public async Task<CurrentStaffResponse> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var user = await StaffPermissionGuard.RequireActiveStaffAsync(dbContext, currentUserContext, cancellationToken);
        return await BuildStaffResponseAsync(user, cancellationToken);
    }

    private async Task<CurrentStaffResponse> BuildStaffResponseAsync(AppUser user, CancellationToken cancellationToken)
    {
        var normalizedEmail = user.NormalizedEmail ?? StaffPermissionGuard.NormalizeEmail(user.Email ?? string.Empty);

        var clubPermissions = await dbContext.ClubUserPermissions
            .AsNoTracking()
            .Where(p => p.Status == ClubPermissionStatus.ACTIVE
                && (p.UserId == user.Id || p.NormalizedEmail == normalizedEmail)
                && p.Club != null
                && p.Club.IsActive)
            .OrderBy(p => p.Club!.Name)
            .ThenBy(p => p.Role)
            .Select(p => new StaffClubRoleSummary(p.ClubId, p.Club!.Name, p.Role))
            .ToListAsync(cancellationToken);

        return new CurrentStaffResponse(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.IsSystemAdmin,
            user.LastLoginAtUtc,
            clubPermissions);
    }
}
