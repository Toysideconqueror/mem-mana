using System.Net;
using System.Text.Json;
using ClubRecruitment.Application.Services;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T8 staff side: list/search/detail, interviewer scope and internal notes.</summary>
public sealed class StaffApplicationApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task ManagerAndRecruiter_SeeEveryApplication_WithNotes_AndCanSearch()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var first = await flow.ApplyAsync("SE111111");
        var second = await flow.ApplyAsync("SE222222");
        await flow.ScreenAsync(first.Id, "PASS");
        var (recruiter, _, _) = await flow.GrantAsync("RECRUITER");

        var managerList = await flow.JsonAsync(flow.Manager, $"/api/campaigns/{flow.CampaignId}/applications");
        var recruiterList = await flow.JsonAsync(recruiter, $"/api/campaigns/{flow.CampaignId}/applications");
        var search = await flow.JsonAsync(flow.Manager, $"/api/campaigns/{flow.CampaignId}/applications?search=se2222");
        var detail = await flow.JsonAsync(recruiter, $"/api/applications/{first.Id}");

        Assert.Equal([first.Id, second.Id], managerList.EnumerateArray().Select(a => a.GetProperty("id").GetGuid()));
        Assert.Equal(2, recruiterList.GetArrayLength());
        Assert.Equal(second.Id, Assert.Single(search.EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal("PASS", managerList[0].GetProperty("screeningDecision").GetString());
        Assert.False(managerList[0].GetProperty("screeningPublished").GetBoolean());
        Assert.Equal("Ghi chú nội bộ V1", detail.GetProperty("screeningNote").GetString());
        Assert.Equal(first.Email, detail.GetProperty("email").GetString());
        Assert.False(string.IsNullOrEmpty(detail.GetProperty("consentText").GetString()));
    }

    [Fact]
    public async Task Interviewer_SeesOnlyApplicantsBookedInTheirAssignedSlot_WithoutNotes()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var mine = await flow.InvitedAsync();
        var elsewhere = await flow.InvitedAsync();
        var notBooked = await flow.InvitedAsync();
        var mySlot = await flow.SlotAsync();
        var otherSlot = await flow.SlotAsync(hour: 13);
        await flow.BookedAsync(mine, mySlot);
        await flow.BookedAsync(elsewhere, otherSlot);
        var (interviewer, _, permissionId) = await flow.GrantAsync("INTERVIEWER");
        await flow.AssignAsync(mySlot, permissionId);

        var list = await flow.JsonAsync(interviewer, $"/api/campaigns/{flow.CampaignId}/applications");
        var detail = await flow.JsonAsync(interviewer, $"/api/applications/{mine.Id}");
        var other = await flow.SendAsync(interviewer, HttpMethod.Get, $"/api/applications/{elsewhere.Id}");
        var unbooked = await flow.SendAsync(interviewer, HttpMethod.Get, $"/api/applications/{notBooked.Id}");

        Assert.Equal(mine.Id, Assert.Single(list.EnumerateArray()).GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("screeningNote").ValueKind);
        Assert.Equal(mySlot, detail.GetProperty("booking").GetProperty("slotId").GetGuid());
        await FoundationTests.AssertErrorAsync(other, HttpStatusCode.Forbidden, StaffApplicationService.ApplicationForbidden);
        await FoundationTests.AssertErrorAsync(unbooked, HttpStatusCode.Forbidden, StaffApplicationService.ApplicationForbidden);
    }

    [Fact]
    public async Task Interviewer_LosesTheApplicant_WhenTheyChangeSlot_OrTheAssignmentIsRevoked()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var mySlot = await flow.SlotAsync();
        var otherSlot = await flow.SlotAsync(hour: 13);
        await flow.BookedAsync(applicant, mySlot);
        var (interviewer, _, permissionId) = await flow.GrantAsync("INTERVIEWER");
        await flow.AssignAsync(mySlot, permissionId);
        Assert.Equal(HttpStatusCode.OK,
            (await flow.SendAsync(interviewer, HttpMethod.Get, $"/api/applications/{applicant.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await flow.ChangeAsync(applicant, otherSlot)).StatusCode);
        await FoundationTests.AssertErrorAsync(
            await flow.SendAsync(interviewer, HttpMethod.Get, $"/api/applications/{applicant.Id}"),
            HttpStatusCode.Forbidden, StaffApplicationService.ApplicationForbidden);

        await flow.RevokeAsync(permissionId);
        await FoundationTests.AssertErrorAsync(
            await flow.SendAsync(interviewer, HttpMethod.Get, $"/api/campaigns/{flow.CampaignId}/applications"),
            HttpStatusCode.Forbidden, "PERMISSION_REVOKED");
    }

    [Fact]
    public async Task OtherClubStaff_Anonymous_AndUnknownIds_AreRefused()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.ApplyAsync();
        var otherFlow = await RecruitmentFlow.StartAsync(factory);

        await FoundationTests.AssertErrorAsync(
            await flow.SendAsync(otherFlow.Manager, HttpMethod.Get, $"/api/applications/{applicant.Id}"),
            HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(
            await flow.SendAsync(otherFlow.Manager, HttpMethod.Get, $"/api/campaigns/{flow.CampaignId}/applications"),
            HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        await FoundationTests.AssertErrorAsync(await flow.Client.GetAsync($"/api/applications/{applicant.Id}"),
            HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await FoundationTests.AssertErrorAsync(
            await flow.SendAsync(flow.Manager, HttpMethod.Get, $"/api/applications/{Guid.NewGuid()}"),
            HttpStatusCode.NotFound, StaffApplicationService.ApplicationNotFound);
    }
}
