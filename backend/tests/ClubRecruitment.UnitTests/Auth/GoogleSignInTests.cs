using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Auth;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.Auth;

public class GoogleSignInTests
{
    private sealed class StubCurrentUserContext(Guid? userId = null) : ICurrentUserContext
    {
        public Guid? UserId { get; set; } = userId;
    }

    private sealed class StubGoogleTokenVerifier(VerifiedGoogleUser verifiedUser) : IGoogleTokenVerifier
    {
        public Task<VerifiedGoogleUser> VerifyIdTokenAsync(string idToken, CancellationToken cancellationToken = default)
            => Task.FromResult(verifiedUser);
    }

    private sealed class StubJwtTokenGenerator : IJwtTokenGenerator
    {
        public (string AccessToken, DateTime ExpiresAtUtc) GenerateStaffToken(AppUser user)
            => ($"jwt-for-{user.Id}", DateTime.UtcNow.AddHours(2));
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task LoginWithGoogleAsync_UnauthorizedGmail_RejectsAndDoesNotCreateAccount()
    {
        await using var db = CreateDbContext();
        var verifier = new StubGoogleTokenVerifier(new VerifiedGoogleUser(
            "google-sub-1",
            "stranger@gmail.com",
            true,
            "Stranger"));

        var service = new AuthService(
            db,
            new StubCurrentUserContext(),
            verifier,
            new StubJwtTokenGenerator(),
            bootstrapSystemAdminEmails: []);

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.LoginWithGoogleAsync(new GoogleLoginRequest("valid-google-id-token")));

        Assert.Equal("GOOGLE_EMAIL_NOT_AUTHORIZED", ex.ErrorCode);
        Assert.Equal(0, await db.Users.CountAsync());
    }

    [Fact]
    public async Task LoginWithGoogleAsync_GrantedGmailSucceeds_AndRevocationBlocksSubsequentAccess()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "AI Club", Slug = "ai-club", IsActive = true };
        var admin = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "root@edu.vn",
            NormalizedEmail = "ROOT@EDU.VN",
            UserName = "root@edu.vn",
            NormalizedUserName = "ROOT@EDU.VN",
            FullName = "Root",
            IsSystemAdmin = true,
            IsActive = true
        };
        var permission = new ClubUserPermission
        {
            ClubId = club.Id,
            Email = "recruiter@gmail.com",
            NormalizedEmail = "RECRUITER@GMAIL.COM",
            Role = ClubRole.RECRUITER,
            Status = ClubPermissionStatus.ACTIVE,
            GrantedByUserId = admin.Id,
            GrantedAtUtc = DateTime.UtcNow
        };

        db.Clubs.Add(club);
        db.Users.Add(admin);
        db.ClubUserPermissions.Add(permission);
        await db.SaveChangesAsync();

        var userCtx = new StubCurrentUserContext();
        var verifier = new StubGoogleTokenVerifier(new VerifiedGoogleUser(
            "google-sub-99",
            "Recruiter@gmail.com",
            true,
            "Tran Thi B"));

        var service = new AuthService(
            db,
            userCtx,
            verifier,
            new StubJwtTokenGenerator(),
            bootstrapSystemAdminEmails: []);

        var loginResult = await service.LoginWithGoogleAsync(new GoogleLoginRequest("google-token"));

        Assert.StartsWith("jwt-for-", loginResult.AccessToken);
        Assert.Single(loginResult.User.ClubPermissions);
        Assert.Equal(ClubRole.RECRUITER, loginResult.User.ClubPermissions[0].Role);

        // Link UserId verified on permission
        var reloadedPerm = await db.ClubUserPermissions.FirstAsync(p => p.Id == permission.Id);
        Assert.Equal(loginResult.User.Id, reloadedPerm.UserId);

        // Now revoke permission and verify subsequent GetCurrentUserAsync is blocked immediately!
        reloadedPerm.Status = ClubPermissionStatus.REVOKED;
        reloadedPerm.RevokedAtUtc = DateTime.UtcNow;
        reloadedPerm.RevokedByUserId = admin.Id;
        await db.SaveChangesAsync();

        userCtx.UserId = loginResult.User.Id;
        var ex = await Assert.ThrowsAsync<ForbiddenException>(() => service.GetCurrentUserAsync());
        Assert.Equal("STAFF_PERMISSION_REVOKED", ex.ErrorCode);

        // Re-login with Google after revocation also rejected!
        var ex2 = await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.LoginWithGoogleAsync(new GoogleLoginRequest("google-token")));
        Assert.Equal("GOOGLE_EMAIL_NOT_AUTHORIZED", ex2.ErrorCode);
    }
}
