using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T18: interview summary, round-2 decision, publish with email #5, changes after publishing.</summary>
public sealed class InterviewResultApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Task<HttpResponseMessage> DecideAsync(RecruitmentFlow flow, string token, Guid applicationId,
        string decision, string? reason = null) =>
        flow.SendAsync(token, HttpMethod.Put, $"/api/applications/{applicationId}/interview-result",
            new { decision, note = "Ghi chú V2 nội bộ", reason });

    [Fact]
    public async Task Summary_AveragesSubmittedEvaluationsOnly_AndListsEveryInvitedApplicant()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var booked = await flow.InvitedAsync();
        var notBooked = await flow.InvitedAsync();
        var slotId = await flow.SlotAsync();
        await flow.BookedAsync(booked, slotId);
        var criterion = await EvaluationApiTests.CriterionAsync(flow, "Giao tiếp", 0, 10);
        var scores = new List<int> { 6, 9 };
        foreach (var score in scores)
        {
            var (interviewer, _, permission) = await flow.GrantAsync("INTERVIEWER");
            await flow.AssignAsync(slotId, permission);
            var created = await flow.SendAsync(interviewer, HttpMethod.Post, $"/api/applications/{booked.Id}/evaluations",
                new { scores = new[] { new { criterionId = criterion, score } } });
            var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.OK,
                (await flow.SendAsync(interviewer, HttpMethod.Post, $"/api/evaluations/{id}/submit")).StatusCode);
        }

        var (drafter, _, drafterPermission) = await flow.GrantAsync("INTERVIEWER");
        await flow.AssignAsync(slotId, drafterPermission);
        await flow.SendAsync(drafter, HttpMethod.Post, $"/api/applications/{booked.Id}/evaluations",
            new { scores = new[] { new { criterionId = criterion, score = 0 } } });

        var summary = await flow.JsonAsync(flow.Manager, $"/api/campaigns/{flow.CampaignId}/interview-summary");
        var (interviewerOnly, _, _) = await flow.GrantAsync("INTERVIEWER");
        var forbidden = await flow.SendAsync(interviewerOnly, HttpMethod.Get,
            $"/api/campaigns/{flow.CampaignId}/interview-summary");

        var rows = summary.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal([booked.Id, notBooked.Id], rows.Select(r => r.GetProperty("applicationId").GetGuid()));
        Assert.Equal(2, rows[0].GetProperty("submittedEvaluations").GetInt32());
        Assert.Equal(1, rows[0].GetProperty("draftEvaluations").GetInt32());
        Assert.Equal(7.5, rows[0].GetProperty("averageTotal").GetDouble());
        Assert.Equal(7.5, rows[0].GetProperty("criterionAverages")[0].GetProperty("average").GetDouble());
        Assert.Equal(slotId, rows[0].GetProperty("slotId").GetGuid());
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("averageTotal").ValueKind);
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("decision").ValueKind);
        await FoundationTests.AssertErrorAsync(forbidden, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
    }

    [Fact]
    public async Task Publish_NeedsEveryInvitedDecision_SendsEmail5Once_AndShowsTheFinalStatus()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var accepted = await flow.InvitedAsync();
        var rejected = await flow.InvitedAsync();
        var notInvited = await flow.ApplyAsync();
        await flow.ScreenAsync(notInvited.Id, "FAIL");
        await flow.PublishScreeningAsync();
        var (recruiter, _, _) = await flow.GrantAsync("RECRUITER");

        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(flow, recruiter, accepted.Id, "PASS")).StatusCode);
        await FoundationTests.AssertErrorAsync(await DecideAsync(flow, flow.Manager, notInvited.Id, "PASS"),
            HttpStatusCode.Conflict, InterviewResultService.NotInInterviewRound);
        var incomplete = await flow.SendAsync(flow.Manager, HttpMethod.Post, $"/api/campaigns/{flow.CampaignId}/interview/publish");
        var byRecruiter = await flow.SendAsync(recruiter, HttpMethod.Post, $"/api/campaigns/{flow.CampaignId}/interview/publish");
        var beforePublish = await flow.MyApplicationAsync(accepted);
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(flow, flow.Manager, rejected.Id, "FAIL")).StatusCode);

        var publish = await flow.SendAsync(flow.Manager, HttpMethod.Post, $"/api/campaigns/{flow.CampaignId}/interview/publish");
        var again = await flow.SendAsync(flow.Manager, HttpMethod.Post, $"/api/campaigns/{flow.CampaignId}/interview/publish");

        var error = await FoundationTests.AssertErrorAsync(incomplete, HttpStatusCode.Conflict, InterviewResultService.Incomplete);
        Assert.Equal(1, error.GetProperty("details").GetProperty("undecidedCount").GetInt32());
        await FoundationTests.AssertErrorAsync(byRecruiter, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        Assert.Equal("INTERVIEW_INVITED", beforePublish.GetProperty("status").GetString());
        var body = await publish.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.GetProperty("publishedCount").GetInt32());
        Assert.Equal(1, body.GetProperty("passCount").GetInt32());
        Assert.Equal(0, (await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("publishedCount").GetInt32());
        Assert.Equal("ACCEPTED", (await flow.MyApplicationAsync(accepted)).GetProperty("status").GetString());
        Assert.Equal("REJECTED", (await flow.MyApplicationAsync(rejected)).GetProperty("status").GetString());
        var mail = Assert.Single(flow.Emails.Sent, m => m.To == accepted.Email && m.Type == EmailType.FinalResult);
        Assert.Equal($"application:{accepted.Id}:interview:result", mail.IdempotencyKey);
        Assert.DoesNotContain("Ghi chú V2", mail.HtmlBody);
        Assert.Single(flow.Emails.Sent, m => m.To == rejected.Email && m.Type == EmailType.FinalResult);

        // After round 2 is published, booking and evaluating are closed.
        await FoundationTests.AssertErrorAsync(await flow.BookAsync(rejected, await flow.SlotAsync()),
            HttpStatusCode.Conflict, "BOOKING_DEADLINE_PASSED");
    }

    [Fact]
    public async Task ChangeAfterPublish_ManagerOnly_ReasonRequired_LoggedInHistory_AndEmailed()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var (recruiter, _, _) = await flow.GrantAsync("RECRUITER");
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(flow, flow.Manager, applicant.Id, "FAIL")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await flow.SendAsync(flow.Manager, HttpMethod.Post,
            $"/api/campaigns/{flow.CampaignId}/interview/publish")).StatusCode);

        var byRecruiter = await DecideAsync(flow, recruiter, applicant.Id, "PASS", "Nhập nhầm");
        var noReason = await DecideAsync(flow, flow.Manager, applicant.Id, "PASS", "  ");
        var pending = await DecideAsync(flow, flow.Manager, applicant.Id, "PENDING", "Xem lại");
        var changed = await DecideAsync(flow, flow.Manager, applicant.Id, "PASS", "Nhập nhầm kết quả");
        var history = await flow.JsonAsync(recruiter, $"/api/applications/{applicant.Id}/result-history");

        await FoundationTests.AssertErrorAsync(byRecruiter, HttpStatusCode.Forbidden, InterviewResultService.ChangeForbidden);
        var reasonError = await FoundationTests.AssertErrorAsync(noReason, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.True(reasonError.GetProperty("details").TryGetProperty("reason", out _));
        await FoundationTests.AssertErrorAsync(pending, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var row = Assert.Single(history.EnumerateArray());
        Assert.Equal("INTERVIEW", row.GetProperty("roundType").GetString());
        Assert.Equal("FAIL", row.GetProperty("oldDecision").GetString());
        Assert.Equal("PASS", row.GetProperty("newDecision").GetString());
        Assert.Equal("Nhập nhầm kết quả", row.GetProperty("reason").GetString());
        Assert.Equal(flow.ManagerEmail, row.GetProperty("changedBy").GetString());
        Assert.Equal("ACCEPTED", (await flow.MyApplicationAsync(applicant)).GetProperty("status").GetString());
        Assert.Equal(2, flow.Emails.Sent.Count(m => m.To == applicant.Email && m.Type == EmailType.FinalResult));
        Assert.True(await flow.QueryAsync(db => db.RoundResults.AnyAsync(r =>
            r.ApplicationId == applicant.Id && r.IsPublished && r.Note == "Ghi chú V2 nội bộ")));
    }

    [Fact]
    public async Task ResultHistory_IsHiddenFromInterviewers()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var slotId = await flow.SlotAsync();
        await flow.BookedAsync(applicant, slotId);
        var (interviewer, _, permission) = await flow.GrantAsync("INTERVIEWER");
        await flow.AssignAsync(slotId, permission);

        await FoundationTests.AssertErrorAsync(
            await flow.SendAsync(interviewer, HttpMethod.Get, $"/api/applications/{applicant.Id}/result-history"),
            HttpStatusCode.Forbidden, "APPLICATION_FORBIDDEN");
    }
}
