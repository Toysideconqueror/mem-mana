using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Services;

namespace ClubRecruitment.IntegrationTests;

/// <summary>POST /api/admin/clubs: SYSTEM_ADMIN creates a club, which is then public and can get a CLUB_MANAGER.</summary>
public sealed class AdminClubApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Create_WithoutToken_IsUnauthorized()
    {
        var response = await _client.PostAsJsonAsync("/api/admin/clubs", new { name = "CLB X" });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Create_ByClubManager_IsForbidden()
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var club = await CreateAsync(admin, new { name = UniqueName() });
        var managerEmail = $"manager.{Guid.NewGuid():N}@gmail.com";
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(admin, $"/api/admin/clubs/{club.GetProperty("id").GetGuid()}/managers",
            new { email = managerEmail })).StatusCode);

        var response = await SendAsync(await LoginAsync(managerEmail), "/api/admin/clubs", new { name = UniqueName() });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Forbidden, "SYSTEM_ADMIN_REQUIRED");
    }

    [Fact]
    public async Task Create_BySystemAdmin_IsPublicAndAcceptsAManager()
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var slug = $"clb-{Guid.NewGuid():N}"[..20];

        var club = await CreateAsync(admin, new
        {
            name = "  CLB Nhiếp ảnh  ", slug = slug.ToUpperInvariant(), description = " Chụp ảnh ", logoUrl = "https://example.com/logo.png"
        });

        Assert.Equal(slug, club.GetProperty("slug").GetString());
        Assert.Equal("CLB Nhiếp ảnh", club.GetProperty("name").GetString());
        Assert.Equal("Chụp ảnh", club.GetProperty("description").GetString());
        Assert.Equal("https://example.com/logo.png", club.GetProperty("logoUrl").GetString());

        var publicClub = await _client.GetFromJsonAsync<JsonElement>($"/api/public/clubs/{slug}");
        Assert.Equal(club.GetProperty("id").GetGuid(), publicClub.GetProperty("id").GetGuid());

        var grant = await SendAsync(admin, $"/api/admin/clubs/{club.GetProperty("id").GetGuid()}/managers",
            new { email = $"manager.{Guid.NewGuid():N}@gmail.com" });
        Assert.Equal(HttpStatusCode.Created, grant.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutSlug_MakesItFromTheName()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var club = await CreateAsync(await LoginAsync(ApiFactory.SystemAdminEmail), new { name = $"CLB Đổi mới & Sáng tạo {suffix}" });

        Assert.Equal($"clb-doi-moi-sang-tao-{suffix}", club.GetProperty("slug").GetString());
    }

    [Fact]
    public async Task Create_WithATakenSlug_IsConflict()
    {
        var admin = await LoginAsync(ApiFactory.SystemAdminEmail);
        var slug = $"clb-{Guid.NewGuid():N}"[..20];
        await CreateAsync(admin, new { name = UniqueName(), slug });

        var response = await SendAsync(admin, "/api/admin/clubs", new { name = UniqueName(), slug });

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, "CLUB_SLUG_TAKEN");
    }

    public static TheoryData<string?, string?, string?, string> InvalidRequests => new()
    {
        { null, null, null, "name" },
        { "   ", null, null, "name" },
        { new string('a', 151), null, null, "name" },
        { "CLB X", "Có dấu", null, "slug" },
        { "CLB X", "a--b", null, "slug" },
        { "CLB X", new string('a', 81), null, "slug" },
        { "!!!", null, null, "slug" },
        { "CLB X", "clb-x-valid", "ftp://example.com/logo.png", "logoUrl" },
        { "CLB X", "clb-x-valid", "not a url", "logoUrl" }
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Create_WithInvalidFields_IsValidationError(string? name, string? slug, string? logoUrl, string field)
    {
        var response = await SendAsync(await LoginAsync(ApiFactory.SystemAdminEmail), "/api/admin/clubs",
            new { name, slug, logoUrl });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VALIDATION_ERROR", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("details").TryGetProperty(field, out _), $"details should name '{field}'");
    }

    [Theory]
    [InlineData("CLB Lập trình", "clb-lap-trinh")]
    [InlineData("  Đội  Tình nguyện -- Xanh ", "doi-tinh-nguyen-xanh")]
    [InlineData("Ẩm thực 2026!", "am-thuc-2026")]
    public void Slugify_RemovesVietnameseMarks(string name, string expected) =>
        Assert.Equal(expected, ClubService.Slugify(name));

    private static string UniqueName() => $"CLB {Guid.NewGuid():N}";

    private async Task<JsonElement> CreateAsync(string token, object body)
    {
        var response = await SendAsync(token, "/api/admin/clubs", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<string> LoginAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/dev/login", new { email });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(string token, string url, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }
}
