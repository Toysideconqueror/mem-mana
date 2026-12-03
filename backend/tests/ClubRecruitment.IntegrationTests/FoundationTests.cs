using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubRecruitment.IntegrationTests;

public sealed class FoundationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReportsDatabaseConnected()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/health");

        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal("connected", body.GetProperty("database").GetString());
    }

    [Fact]
    public async Task PublicClubs_ListsTheTwoSeededClubs()
    {
        var clubs = await _client.GetFromJsonAsync<JsonElement[]>("/api/public/clubs");

        Assert.NotNull(clubs);
        Assert.Equal(["clb-lap-trinh", "clb-truyen-thong"], clubs.Select(c => c.GetProperty("slug").GetString()).Order());
    }

    [Fact]
    public async Task PublicClub_BySlug_ReturnsPublicFieldsOnly()
    {
        var club = await _client.GetFromJsonAsync<JsonElement>("/api/public/clubs/CLB-Truyen-Thong");

        Assert.Equal("CLB Truyền thông", club.GetProperty("name").GetString());
        Assert.Equal(["description", "id", "logoUrl", "name", "slug"],
            club.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task PublicClub_UnknownSlug_ReturnsStandardError()
    {
        var response = await _client.GetAsync("/api/public/clubs/khong-ton-tai");

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "CLUB_NOT_FOUND");
    }

    [Fact]
    public async Task UnknownRoute_ReturnsStandardError()
    {
        var response = await _client.GetAsync("/api/does-not-exist");

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task DevLogin_IssuesTokenAndReadsSystemAdminFromConfiguration()
    {
        var response = await _client.PostAsJsonAsync("/api/dev/login", new { email = "  Admin@ClubPass.test " });

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(ApiFactory.SystemAdminEmail, body.GetProperty("email").GetString());
        Assert.True(body.GetProperty("isSystemAdmin").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("accessToken").GetString()));
        Assert.EndsWith("Z", body.GetProperty("expiresAt").GetString());
    }

    [Fact]
    public async Task DevLogin_OtherEmail_IsNotSystemAdmin()
    {
        var body = await (await _client.PostAsJsonAsync("/api/dev/login", new { email = "staff@clubpass.test" }))
            .Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(body.GetProperty("isSystemAdmin").GetBoolean());
    }

    [Fact]
    public async Task DevLogin_InvalidEmail_ReturnsValidationError()
    {
        var response = await _client.PostAsJsonAsync("/api/dev/login", new { email = "not-an-email" });

        var body = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.True(body.GetProperty("details").TryGetProperty("Email", out _));
    }

    [Fact]
    public async Task SeededCampaign_IsPublishedWithScreeningAndInterviewRounds()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var campaign = await db.RecruitmentCampaigns.Include(c => c.Rounds)
            .SingleAsync(c => c.Id == DemoDataSeeder.OpenCampaignId);

        Assert.Equal(CampaignStatus.Published, campaign.Status);
        Assert.True(campaign.OpenAt < DateTime.UtcNow && DateTime.UtcNow < campaign.CloseAt);
        Assert.Equal([RoundType.Screening, RoundType.Interview], campaign.Rounds.OrderBy(r => r.Order).Select(r => r.RoundType));

        // Stored as the same UPPER_SNAKE text the API uses.
        var stored = await db.Database.SqlQueryRaw<string>(
            "SELECT \"RoundType\" AS \"Value\" FROM \"CampaignRounds\" ORDER BY \"Order\"").ToListAsync();
        Assert.Equal(["SCREENING", "INTERVIEW"], stored);
    }

    [Fact]
    public async Task Campaign_OpenAtMustBeBeforeCloseAt_EnforcedByDatabase()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        db.RecruitmentCampaigns.Add(new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = DemoDataSeeder.CodingClubId,
            Title = "Sai thời gian",
            OpenAt = now,
            CloseAt = now.AddDays(-1),
            CreatedAt = now,
            UpdatedAt = now
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task DemoDataSeeder_IsIdempotent()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await DemoDataSeeder.SeedAsync(db, TimeProvider.System);
        await DemoDataSeeder.SeedAsync(db, TimeProvider.System);

        Assert.Equal(2, await db.Clubs.CountAsync());
        Assert.Equal(1, await db.RecruitmentCampaigns.CountAsync(c => c.Id == DemoDataSeeder.OpenCampaignId));
        Assert.Equal(2, await db.CampaignRounds.CountAsync(r => r.CampaignId == DemoDataSeeder.OpenCampaignId));
    }

    internal static async Task<JsonElement> AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("message").GetString()));
        return body;
    }
}

public sealed class ProductionTests(ProductionApiFactory factory) : IClassFixture<ProductionApiFactory>
{
    [Fact]
    public async Task DevLogin_DoesNotExistOutsideDevelopment()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/dev/login", new { email = "a@clubpass.test" });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Migrations_ContainNoDemoData()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(0, await db.Clubs.CountAsync());
        Assert.Equal(0, await db.RecruitmentCampaigns.CountAsync());
    }

    [Fact]
    public async Task Swagger_IsOffByDefaultOutsideDevelopment()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
