using System.Net;
using System.Text.Json;
using ClubRecruitment.Application.Services;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T21: live funnel numbers, rates with numerator/denominator, "Chưa có dữ liệu" when 0/0.</summary>
public sealed class CampaignStatsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task EmptyCampaign_ShowsNoData_ForEveryRate()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);

        var stats = await flow.JsonAsync(flow.Manager, $"/api/campaigns/{flow.CampaignId}/stats");

        Assert.Equal(0, stats.GetProperty("totalApplications").GetInt32());
        Assert.All(stats.GetProperty("rates").EnumerateArray(), rate =>
        {
            Assert.Equal(CampaignStatsService.NoData, rate.GetProperty("display").GetString());
            Assert.Equal(JsonValueKind.Null, rate.GetProperty("percent").ValueKind);
        });
        Assert.Contains("điểm danh", stats.GetProperty("note").GetString());
    }

    [Fact]
    public async Task Funnel_CountsEveryStage_AndIsStaffOnly()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var booked = await flow.InvitedAsync();
        await flow.InvitedAsync();
        var failed = await flow.ApplyAsync();
        await flow.ScreenAsync(failed.Id, "FAIL");
        await flow.PublishScreeningAsync();
        await flow.ApplyAsync();
        await flow.BookedAsync(booked, await flow.SlotAsync());
        Assert.Equal(HttpStatusCode.OK, (await flow.SendAsync(flow.Manager, HttpMethod.Put,
            $"/api/applications/{booked.Id}/interview-result", new { decision = "PASS" })).StatusCode);
        var (recruiter, _, _) = await flow.GrantAsync("RECRUITER");
        var (interviewer, _, _) = await flow.GrantAsync("INTERVIEWER");

        var stats = await flow.JsonAsync(recruiter, $"/api/campaigns/{flow.CampaignId}/stats");
        var forbidden = await flow.SendAsync(interviewer, HttpMethod.Get, $"/api/campaigns/{flow.CampaignId}/stats");

        Assert.Equal(4, stats.GetProperty("totalApplications").GetInt32());
        Assert.Equal(2, stats.GetProperty("screeningPass").GetInt32());
        Assert.Equal(1, stats.GetProperty("screeningFail").GetInt32());
        Assert.Equal(1, stats.GetProperty("screeningUndecided").GetInt32());
        Assert.Equal(2, stats.GetProperty("invited").GetInt32());
        Assert.Equal(1, stats.GetProperty("booked").GetInt32());
        Assert.Equal(1, stats.GetProperty("interviewPass").GetInt32());
        Assert.Equal(1, stats.GetProperty("interviewUndecided").GetInt32());
        var rates = stats.GetProperty("rates").EnumerateArray().ToDictionary(r => r.GetProperty("key").GetString()!);
        Assert.Equal("50% (2/4)", rates["screeningPassRate"].GetProperty("display").GetString());
        Assert.Equal("50% (1/2)", rates["bookingRate"].GetProperty("display").GetString());
        Assert.Equal("25% (1/4)", rates["acceptanceRate"].GetProperty("display").GetString());
        await FoundationTests.AssertErrorAsync(forbidden, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }
}
