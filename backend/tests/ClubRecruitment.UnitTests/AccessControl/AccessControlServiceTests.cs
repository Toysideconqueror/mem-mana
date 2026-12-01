using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.AccessControl;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.AccessControl;

public class AccessControlServiceTests
{
    private sealed class MutableUserContext(Guid? userId) : ICurrentUserContext
    {
        public Guid? UserId { get; set; } = userId;
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static AppUser CreateStaff(string email, bool isSystemAdmin = false) => new()
    {
        Id = Guid.NewGuid(),
        Email = email.ToLowerInvariant(),
        NormalizedEmail = email.Trim().ToUpperInvariant(),
        UserName = email.ToLowerInvariant(),
        NormalizedUserName = email.Trim().ToUpperInvariant(),
        FullName = email,
        IsSystemAdmin = isSystemAdmin,
        IsActive = true
    };

    [Fact]
    public async Task SystemAdminGrantsClubManager_AndClubManagerGrantsAndRevokesClubStaff()
    {
        await using var db = CreateDbContext();
        var clubA = new Club { Name = "Club A", Slug = "club-a", IsActive = true };
        var clubB = new Club { Name = "Club B", Slug = "club-b", IsActive = true };
        var sysAdmin = CreateStaff("admin@system.edu.vn", isSystemAdmin: true);
        var manager = CreateStaff("manager@club.edu.vn");
        var recruiter = CreateStaff("recruiter@club.edu.vn");

        db.Clubs.AddRange(clubA, clubB);
        db.Users.AddRange(sysAdmin, manager, recruiter);
        await db.SaveChangesAsync();

        var ctx = new MutableUserContext(sysAdmin.Id);
        var service = new AccessControlService(db, ctx);

        // 1. System Admin grants first CLUB_MANAGER for Club A
        var managerPerm = await service.GrantClubPermissionAsync(new GrantClubPermissionRequest(
            clubA.Id,
            "  Manager@Club.edu.vn ",
            ClubRole.CLUB_MANAGER));

        Assert.Equal("MANAGER@CLUB.EDU.VN", managerPerm.NormalizedEmail);
        Assert.Equal(ClubRole.CLUB_MANAGER, managerPerm.Role);
        Assert.Equal(ClubPermissionStatus.ACTIVE, managerPerm.Status);

        // 2. Switch to Club Manager: can grant RECRUITER in Club A, cannot grant CLUB_MANAGER or touch Club B
        ctx.UserId = manager.Id;

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GrantClubPermissionAsync(new GrantClubPermissionRequest(
                clubA.Id,
                "other@club.edu.vn",
                ClubRole.CLUB_MANAGER)));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GrantClubPermissionAsync(new GrantClubPermissionRequest(
                clubB.Id,
                "recruiter@club.edu.vn",
                ClubRole.RECRUITER)));

        var recruiterPerm = await service.GrantClubPermissionAsync(new GrantClubPermissionRequest(
            clubA.Id,
            "recruiter@club.edu.vn",
            ClubRole.RECRUITER));

        Assert.Equal(ClubPermissionStatus.ACTIVE, recruiterPerm.Status);

        // 3. Revoke permission -> soft revoke, blocks subsequent access immediately
        var revoked = await service.RevokeClubPermissionAsync(recruiterPerm.Id);
        Assert.Equal(ClubPermissionStatus.REVOKED, revoked.Status);
        Assert.NotNull(revoked.RevokedAtUtc);

        ctx.UserId = recruiter.Id;
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetClubPermissionsAsync(clubA.Id));
    }
}
