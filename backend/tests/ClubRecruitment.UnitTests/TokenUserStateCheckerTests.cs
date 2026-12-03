using System.Security.Claims;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Auth;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests;

/// <summary>
/// A JWT carries the role and club at sign-in time. After an Admin changes a user's role or club
/// (or the user is deleted) the old token must stop working instead of keeping the old permissions.
/// </summary>
public sealed class TokenUserStateCheckerTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _db = null!;
    private Club _clubA = null!;
    private Club _clubB = null!;
    private User _interviewer = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();

        _clubA = new Club { Id = Guid.NewGuid(), Name = "Club A", Slug = "club-a" };
        _clubB = new Club { Id = Guid.NewGuid(), Name = "Club B", Slug = "club-b" };
        _interviewer = new User
        {
            Id = Guid.NewGuid(), Email = "iv@test.vn", FullName = "Interviewer", PasswordHash = "hashed",
            Role = UserRole.Interviewer, ClubId = _clubA.Id
        };
        _db.Clubs.AddRange(_clubA, _clubB);
        _db.Users.Add(_interviewer);
        await _db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task TokenMatchingCurrentRoleAndClub_IsCurrent()
    {
        Assert.True(await Checker().IsCurrentAsync(Principal(_interviewer.Id, "Interviewer", _clubA.Id)));
    }

    [Fact]
    public async Task ApplicantTokenWithoutClub_IsCurrent()
    {
        var applicant = await AddUserAsync(UserRole.Applicant, null);

        Assert.True(await Checker().IsCurrentAsync(Principal(applicant.Id, "Applicant", null)));
    }

    [Fact]
    public async Task RoleChangedAfterSignIn_IsNotCurrent()
    {
        var oldToken = Principal(_interviewer.Id, "Interviewer", _clubA.Id);
        await UpdateUserAsync(UserRole.Applicant, null);

        Assert.False(await Checker().IsCurrentAsync(oldToken));
    }

    [Fact]
    public async Task ClubChangedAfterSignIn_IsNotCurrent()
    {
        var oldToken = Principal(_interviewer.Id, "Interviewer", _clubA.Id);
        await UpdateUserAsync(UserRole.Interviewer, _clubB.Id);

        Assert.False(await Checker().IsCurrentAsync(oldToken));
    }

    [Fact]
    public async Task PromotedToAdminAfterSignIn_IsNotCurrent()
    {
        var oldToken = Principal(_interviewer.Id, "Interviewer", _clubA.Id);
        await UpdateUserAsync(UserRole.Admin, null);

        Assert.False(await Checker().IsCurrentAsync(oldToken));
    }

    [Fact]
    public async Task DeletedUser_IsNotCurrent()
    {
        var token = Principal(_interviewer.Id, "Interviewer", _clubA.Id);
        _db.Users.Remove(_interviewer);
        await _db.SaveChangesAsync();

        Assert.False(await Checker().IsCurrentAsync(token));
    }

    [Theory]
    [InlineData(null, "Interviewer")]
    [InlineData("not-a-guid", "Interviewer")]
    [InlineData("VALID", null)]
    [InlineData("VALID", "Superuser")]
    public async Task MissingOrInvalidClaims_IsNotCurrent(string? sub, string? role)
    {
        var claims = new List<Claim>();
        if (sub is not null)
        {
            claims.Add(new Claim("sub", sub == "VALID" ? _interviewer.Id.ToString() : sub));
        }

        if (role is not null)
        {
            claims.Add(new Claim("role", role));
        }

        claims.Add(new Claim("club_id", _clubA.Id.ToString()));

        Assert.False(await Checker().IsCurrentAsync(new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"))));
    }

    private TokenUserStateChecker Checker()
    {
        _db.ChangeTracker.Clear();
        return new TokenUserStateChecker(_db);
    }

    private async Task UpdateUserAsync(UserRole role, Guid? clubId)
    {
        var user = await _db.Users.SingleAsync(u => u.Id == _interviewer.Id);
        user.Role = role;
        user.ClubId = clubId;
        await _db.SaveChangesAsync();
    }

    private async Task<User> AddUserAsync(UserRole role, Guid? clubId)
    {
        var user = new User
        {
            Id = Guid.NewGuid(), Email = $"{Guid.NewGuid():N}@test.vn", FullName = "User", PasswordHash = "hashed",
            Role = role, ClubId = clubId
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }

    private static ClaimsPrincipal Principal(Guid userId, string role, Guid? clubId)
    {
        var claims = new List<Claim> { new("sub", userId.ToString()), new("role", role) };
        if (clubId is not null)
        {
            claims.Add(new Claim("club_id", clubId.Value.ToString()));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
    }
}
