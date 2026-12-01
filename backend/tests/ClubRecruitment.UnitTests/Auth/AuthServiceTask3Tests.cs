using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.Auth;

public class AuthServiceTask3Tests
{
    private sealed class StubCurrentUserContext(Guid? userId) : ICurrentUserContext
    {
        public Guid? UserId => userId;
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task GetCurrentUserAsync_ActiveStaffWithClubPermission_ReturnsCurrentStaffInfo()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "Tech Club", Slug = "tech-club", IsActive = true };
        var staff = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "staff@club.edu.vn",
            NormalizedEmail = "STAFF@CLUB.EDU.VN",
            UserName = "staff@club.edu.vn",
            NormalizedUserName = "STAFF@CLUB.EDU.VN",
            FullName = "Nguyen Van A",
            IsActive = true,
            IsSystemAdmin = false,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Clubs.Add(club);
        db.Users.Add(staff);
        db.ClubUserPermissions.Add(new ClubUserPermission
        {
            ClubId = club.Id,
            UserId = staff.Id,
            Email = "staff@club.edu.vn",
            NormalizedEmail = "STAFF@CLUB.EDU.VN",
            Role = ClubRole.RECRUITER,
            Status = ClubPermissionStatus.ACTIVE,
            GrantedByUserId = staff.Id,
            GrantedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var authService = new AuthService(db, new StubCurrentUserContext(staff.Id));
        var me = await authService.GetCurrentUserAsync();

        Assert.Equal(staff.Id, me.Id);
        Assert.Equal("staff@club.edu.vn", me.Email);
        Assert.Equal("Nguyen Van A", me.FullName);
        Assert.False(me.IsSystemAdmin);
        Assert.Single(me.ClubPermissions);
    }

    [Fact]
    public async Task GetCurrentUserAsync_UnauthenticatedOrInactive_ThrowsExpectedException()
    {
        await using var db = CreateDbContext();
        var inactiveStaff = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "inactive@club.edu.vn",
            NormalizedEmail = "INACTIVE@CLUB.EDU.VN",
            UserName = "inactive@club.edu.vn",
            NormalizedUserName = "INACTIVE@CLUB.EDU.VN",
            FullName = "Inactive User",
            IsActive = false,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(inactiveStaff);
        await db.SaveChangesAsync();

        var unauthService = new AuthService(db, new StubCurrentUserContext(null));
        await Assert.ThrowsAsync<UnauthorizedException>(() => unauthService.GetCurrentUserAsync());

        var inactiveService = new AuthService(db, new StubCurrentUserContext(inactiveStaff.Id));
        var ex = await Assert.ThrowsAsync<ForbiddenException>(() => inactiveService.GetCurrentUserAsync());
        Assert.Equal("STAFF_ACCOUNT_INACTIVE", ex.ErrorCode);
    }
}
