using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Auth;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests;

public sealed class BackboneContractTests
{
    [Fact]
    public void UserRole_ContainsExactlyFourActors()
    {
        Assert.Equal(
            ["Admin", "ClubManager", "Interviewer", "Applicant"],
            Enum.GetNames<UserRole>());
    }

    [Fact]
    public void ApplicationStatus_ContainsAllTwoRoundStates()
    {
        var names = Enum.GetNames<ApplicationStatus>();
        Assert.Equal(
            [
                "Submitted",
                "ApprovedForRound1",
                "Round1Booked",
                "Round1Passed",
                "Round1Failed",
                "Round2Booked",
                "Accepted",
                "Rejected"
            ],
            names);
    }

    [Fact]
    public void Pbkdf2PasswordHasher_HashesAndVerifiesPassword()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash = hasher.HashPassword("Password123!");

        Assert.NotEqual("Password123!", hash);
        Assert.True(hasher.VerifyPassword("Password123!", hash));
        Assert.False(hasher.VerifyPassword("WrongPassword!", hash));
    }

    [Fact]
    public void JwtTokenGenerator_IssuesValidTokenWithRoleAndClubClaims()
    {
        var options = new JwtOptions
        {
            Key = "ClubPass-Super-Secret-Signing-Key-At-Least-32-Bytes!",
            Issuer = "ClubPass",
            Audience = "ClubPass",
            ExpiryMinutes = 60
        };
        var generator = new JwtTokenGenerator(options);
        var clubId = Guid.NewGuid();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "manager@clubpass.vn",
            FullName = "Club Manager",
            PasswordHash = "hashed",
            Role = UserRole.ClubManager,
            ClubId = clubId
        };

        var token = generator.GenerateToken(user);
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal(user.Id.ToString(), parsed.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("ClubManager", parsed.Claims.First(c => c.Type == ClaimTypes.Role || c.Type == "role").Value);
        Assert.Equal(clubId.ToString(), parsed.Claims.First(c => c.Type == "club_id").Value);
    }

    [Fact]
    public async Task DbSeeder_SeedsFourDemoActorsAndTwoRoundCampaignIdempotently()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new AppDbContext(dbOptions);
        await db.Database.EnsureCreatedAsync();

        var hasher = new Pbkdf2PasswordHasher();
        await DbSeeder.SeedAsync(db, hasher);
        await DbSeeder.SeedAsync(db, hasher); // Must be idempotent

        Assert.Equal(1, await db.Clubs.CountAsync());
        Assert.Equal(4, await db.Users.CountAsync());
        Assert.Equal(1, await db.Campaigns.CountAsync());
        Assert.Equal(2, await db.InterviewSlots.CountAsync());

        var emails = await db.Users.Select(u => u.Email).OrderBy(e => e).ToListAsync();
        Assert.Equal(
            ["admin@clubpass.vn", "applicant@clubpass.vn", "interviewer@clubpass.vn", "manager@clubpass.vn"],
            emails);

        var rounds = await db.InterviewSlots.Select(s => s.RoundNumber).OrderBy(r => r).ToListAsync();
        Assert.Equal([1, 2], rounds);
    }
}
