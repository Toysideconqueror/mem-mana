using ClubRecruitment.Application.DTOs.StaffPermissions;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T4 schema: the database itself refuses duplicate active grants and malformed rows.</summary>
public sealed class ClubUserPermissionSchemaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Grant_IsStoredWithUpperSnakeRoleAndStatus()
    {
        var clubId = await ClubIdAsync(0);
        var grant = Grant(clubId, NewEmail(), StaffRole.ClubManager);
        await SaveAsync(grant);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Database
            .SqlQuery<string>($"""SELECT "Role" || '/' || "Status" AS "Value" FROM "ClubUserPermissions" WHERE "Id" = {grant.Id}""")
            .SingleAsync();
        Assert.Equal("CLUB_MANAGER/ACTIVE", stored);
    }

    [Fact]
    public async Task DuplicateActiveGrant_IsRejectedByTheDatabase()
    {
        var clubId = await ClubIdAsync(0);
        var email = NewEmail();
        await SaveAsync(Grant(clubId, email, StaffRole.Recruiter));

        var error = await SaveFailsAsync(Grant(clubId, email, StaffRole.Recruiter));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("UX_ClubUserPermissions_ActiveGrant", error.ConstraintName);
    }

    [Fact]
    public async Task ParallelDuplicateGrants_ExactlyOneIsStored()
    {
        var clubId = await ClubIdAsync(0);
        var email = NewEmail();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            try
            {
                await SaveAsync(Grant(clubId, email, StaffRole.Interviewer));
                return true;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return false;
            }
        }));

        Assert.Equal(1, results.Count(saved => saved));
        Assert.Equal(1, await CountAsync(email));
    }

    [Fact]
    public async Task RevokedGrant_OtherRoleAndOtherClub_DoNotBlockANewActiveGrant()
    {
        var clubId = await ClubIdAsync(0);
        var otherClubId = await ClubIdAsync(1);
        var email = NewEmail();
        await SaveAsync(Revoked(Grant(clubId, email, StaffRole.Interviewer)));

        await SaveAsync(Grant(clubId, email, StaffRole.Interviewer));
        await SaveAsync(Grant(clubId, email, StaffRole.Recruiter));
        await SaveAsync(Grant(otherClubId, email, StaffRole.Interviewer));

        Assert.Equal(4, await CountAsync(email));
    }

    [Theory]
    [InlineData("Upper@gmail.com")]
    [InlineData(" lead@gmail.com")]
    [InlineData("tail@gmail.com ")]
    [InlineData("in side@gmail.com")]
    [InlineData("tab\t@gmail.com")]
    [InlineData("nguyễn@gmail.com")]
    [InlineData("two@@gmail.com")]
    [InlineData("a@b@gmail.com")]
    [InlineData("gmail.com")]
    [InlineData("@gmail.com")]
    [InlineData("name@")]
    [InlineData("")]
    public async Task Email_MustBeOneNormalizedAsciiAddress(string email)
    {
        var error = await SaveFailsAsync(Grant(await ClubIdAsync(0), email, StaffRole.Recruiter));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal("CK_ClubUserPermissions_Email", error.ConstraintName);
    }

    [Theory]
    [InlineData(PermissionStatus.Revoked, false, false)]
    [InlineData(PermissionStatus.Revoked, true, false)]
    [InlineData(PermissionStatus.Revoked, false, true)]
    [InlineData(PermissionStatus.Active, true, false)]
    [InlineData(PermissionStatus.Active, false, true)]
    [InlineData(PermissionStatus.Active, true, true)]
    public async Task RevokeAudit_MustMatchTheStatus(PermissionStatus status, bool hasRevokedAt, bool hasRevokedBy)
    {
        var grant = Grant(await ClubIdAsync(0), NewEmail(), StaffRole.Recruiter);
        grant.Status = status;
        grant.RevokedAt = hasRevokedAt ? DateTime.UtcNow : null;
        grant.RevokedBy = hasRevokedBy ? "manager@gmail.com" : null;

        var error = await SaveFailsAsync(grant);

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal("CK_ClubUserPermissions_RevokeAudit", error.ConstraintName);
    }

    [Fact]
    public async Task Club_WithPermissionHistory_CannotBeDeleted()
    {
        // A club of its own, so no seeded campaign is what blocks the delete.
        var clubId = Guid.CreateVersion7();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Clubs.Add(new Club { Id = clubId, Slug = $"clb-{clubId:N}", Name = "CLB tạm", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        await SaveAsync(Revoked(Grant(clubId, NewEmail(), StaffRole.Recruiter)));

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlAsync($"""DELETE FROM "Clubs" WHERE "Id" = {clubId}"""));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal("FK_ClubUserPermissions_Clubs_ClubId", error.ConstraintName);
    }

    private static string NewEmail() => $"staff.{Guid.NewGuid():N}@gmail.com";

    private static ClubUserPermission Grant(Guid clubId, string email, StaffRole role) => new()
    {
        Id = Guid.CreateVersion7(),
        ClubId = clubId,
        Email = email,
        Role = role,
        GrantedBy = ApiFactory.SystemAdminEmail,
        GrantedAt = DateTime.UtcNow
    };

    private static ClubUserPermission Revoked(ClubUserPermission grant)
    {
        grant.Status = PermissionStatus.Revoked;
        grant.RevokedBy = ApiFactory.SystemAdminEmail;
        grant.RevokedAt = DateTime.UtcNow;
        return grant;
    }

    private async Task<Guid> ClubIdAsync(int index)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Clubs.OrderBy(club => club.Slug).Select(club => club.Id).ToListAsync())[index];
    }

    private async Task SaveAsync(ClubUserPermission grant)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Add(grant);
        await db.SaveChangesAsync();
    }

    private async Task<PostgresException> SaveFailsAsync(ClubUserPermission grant)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(grant));
        return Assert.IsType<PostgresException>(error.InnerException);
    }

    private async Task<int> CountAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Set<ClubUserPermission>().CountAsync(permission => permission.Email == email);
    }
}
