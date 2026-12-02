using System.IdentityModel.Tokens.Jwt;
using System.Text;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Auth;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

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
    public void JwtTokenGenerator_IssuesValidSignedTokenWithSingleRoleAndClubClaims()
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

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = options.Issuer,
            ValidAudience = options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)),
            RoleClaimType = "role",
            NameClaimType = JwtRegisteredClaimNames.Sub
        }, out _);

        var roleClaims = principal.FindAll("role").Select(c => c.Value).ToList();
        Assert.Single(roleClaims);
        Assert.Equal("ClubManager", roleClaims[0]);
        Assert.True(principal.IsInRole("ClubManager"));
        Assert.Equal(user.Id.ToString(), principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);
        Assert.Equal(clubId.ToString(), principal.FindFirst("club_id")?.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("too-short-key")]
    public void JwtOptions_ResolveKey_ThrowsInProductionWhenMissingOrTooShort(string? rawKey)
    {
        Assert.Throws<InvalidOperationException>(() =>
            JwtOptions.ResolveKey(rawKey, fallbackEnvKey: null, isDevelopment: false));
    }

    [Fact]
    public void JwtOptions_ResolveKey_AllowsDevFallbackOnlyInDevelopment()
    {
        var resolved = JwtOptions.ResolveKey("", fallbackEnvKey: null, isDevelopment: true);
        Assert.True(Encoding.UTF8.GetByteCount(resolved) >= 32);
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
