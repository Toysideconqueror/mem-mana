using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Evaluations;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T16 criteria and evaluations, T17 who may read them (incl. EvaluationViewPermission).</summary>
public sealed class EvaluationApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>A booked applicant, an interviewer assigned to their slot and two criteria (1–5, 0–10).</summary>
    private sealed record Interview(RecruitmentFlow Flow, Applicant Applicant, Guid SlotId, string Interviewer,
        string InterviewerEmail, Guid Communication, Guid Skills);

    private async Task<Interview> InterviewAsync()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var slotId = await flow.SlotAsync();
        await flow.BookedAsync(applicant, slotId);
        var (interviewer, email, permissionId) = await flow.GrantAsync("INTERVIEWER");
        await flow.AssignAsync(slotId, permissionId);
        var communication = await CriterionAsync(flow, "Giao tiếp", 1, 5);
        var skills = await CriterionAsync(flow, "Kỹ năng", 0, 10);
        return new Interview(flow, applicant, slotId, interviewer, email, communication, skills);
    }

    internal static async Task<Guid> CriterionAsync(RecruitmentFlow flow, string name, int min, int max)
    {
        var response = await flow.SendAsync(flow.Manager, HttpMethod.Post, $"/api/campaigns/{flow.CampaignId}/criteria",
            new { name, minScore = min, maxScore = max });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static object Scores(params (Guid Criterion, int Score)[] scores) => new
    {
        comment = "Nhận xét nội bộ",
        scores = scores.Select(s => new { criterionId = s.Criterion, score = s.Score, comment = "ok" })
    };

    private static async Task<Guid> EvaluateAsync(Interview i, object body)
    {
        var response = await i.Flow.SendAsync(i.Interviewer, HttpMethod.Post,
            $"/api/applications/{i.Applicant.Id}/evaluations", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Criteria_AreValidated_ListedInOrder_AndTheRangeLocksOnceScored()
    {
        var i = await InterviewAsync();
        var invalid = await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Post, $"/api/campaigns/{i.Flow.CampaignId}/criteria",
            new { name = " ", minScore = 5, maxScore = 5 });
        var asInterviewer = await i.Flow.SendAsync(i.Interviewer, HttpMethod.Post,
            $"/api/campaigns/{i.Flow.CampaignId}/criteria", new { name = "X", minScore = 0, maxScore = 1 });
        var list = await i.Flow.JsonAsync(i.Interviewer, $"/api/campaigns/{i.Flow.CampaignId}/criteria");

        var errors = (await FoundationTests.AssertErrorAsync(invalid, HttpStatusCode.BadRequest, "VALIDATION_ERROR"))
            .GetProperty("details");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("maxScore", out _));
        await FoundationTests.AssertErrorAsync(asInterviewer, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");
        Assert.Equal(["Giao tiếp", "Kỹ năng"], list.EnumerateArray().Select(c => c.GetProperty("name").GetString()));

        await EvaluateAsync(i, Scores((i.Communication, 4)));
        var url = $"/api/campaigns/{i.Flow.CampaignId}/criteria/{i.Communication}";
        var rerange = await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Put, url,
            new { name = "Giao tiếp", minScore = 1, maxScore = 10 });
        var rename = await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Put, url,
            new { name = "Giao tiếp & thuyết trình", minScore = 1, maxScore = 5, isActive = false });

        await FoundationTests.AssertErrorAsync(rerange, HttpStatusCode.Conflict, EvaluationService.CriterionInUse);
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        Assert.False((await rename.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task AssignedInterviewer_DraftsEditsAndSubmits_ThenTheEvaluationIsFinal()
    {
        var i = await InterviewAsync();
        var id = await EvaluateAsync(i, Scores((i.Communication, 3)));

        var incomplete = await i.Flow.SendAsync(i.Interviewer, HttpMethod.Post, $"/api/evaluations/{id}/submit");
        var outOfRange = await i.Flow.SendAsync(i.Interviewer, HttpMethod.Put, $"/api/evaluations/{id}",
            Scores((i.Skills, 11)));
        var edited = await i.Flow.SendAsync(i.Interviewer, HttpMethod.Put, $"/api/evaluations/{id}",
            Scores((i.Communication, 5), (i.Skills, 8)));
        var submitted = await i.Flow.SendAsync(i.Interviewer, HttpMethod.Post, $"/api/evaluations/{id}/submit");
        var afterSubmit = await i.Flow.SendAsync(i.Interviewer, HttpMethod.Put, $"/api/evaluations/{id}",
            Scores((i.Communication, 1)));
        var second = await i.Flow.SendAsync(i.Interviewer, HttpMethod.Post,
            $"/api/applications/{i.Applicant.Id}/evaluations", Scores());

        var missing = await FoundationTests.AssertErrorAsync(incomplete, HttpStatusCode.Conflict,
            EvaluationService.EvaluationIncomplete);
        Assert.Equal(i.Skills, Assert.Single(missing.GetProperty("details").GetProperty("missingCriterionIds")
            .EnumerateArray()).GetGuid());
        var rangeError = await FoundationTests.AssertErrorAsync(outOfRange, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.True(rangeError.GetProperty("details").TryGetProperty("scores[0].score", out _));
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var body = await submitted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SUBMITTED", body.GetProperty("status").GetString());
        Assert.Equal([5, 8], body.GetProperty("scores").EnumerateArray().Select(s => s.GetProperty("score").GetInt32()));
        await FoundationTests.AssertErrorAsync(afterSubmit, HttpStatusCode.Conflict, EvaluationService.EvaluationSubmitted);
        await FoundationTests.AssertErrorAsync(second, HttpStatusCode.Conflict, EvaluationService.EvaluationExists);
        // No hard delete and no duplicate detail rows after the edit.
        Assert.Equal(2, await i.Flow.QueryAsync(db => db.EvaluationDetails.CountAsync(d => d.EvaluationId == id)));
    }

    [Fact]
    public async Task OnlyTheAuthor_StillAssigned_CanEdit_OthersGetEvaluationForbidden()
    {
        var i = await InterviewAsync();
        var id = await EvaluateAsync(i, Scores((i.Communication, 3)));
        var (colleague, _, colleaguePermission) = await i.Flow.GrantAsync("INTERVIEWER");
        await i.Flow.AssignAsync(i.SlotId, colleaguePermission);
        var (unassigned, _, _) = await i.Flow.GrantAsync("INTERVIEWER");

        var byColleague = await i.Flow.SendAsync(colleague, HttpMethod.Put, $"/api/evaluations/{id}", Scores());
        var byManager = await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Post, $"/api/evaluations/{id}/submit");
        var createUnassigned = await i.Flow.SendAsync(unassigned, HttpMethod.Post,
            $"/api/applications/{i.Applicant.Id}/evaluations", Scores());

        await FoundationTests.AssertErrorAsync(byColleague, HttpStatusCode.Forbidden, EvaluationAccess.EvaluationForbidden);
        await FoundationTests.AssertErrorAsync(byManager, HttpStatusCode.Forbidden, EvaluationAccess.EvaluationForbidden);
        await FoundationTests.AssertErrorAsync(createUnassigned, HttpStatusCode.Forbidden,
            EvaluationAccess.EvaluationForbidden);

        // Once the applicant moves to another slot, the author can no longer edit their draft.
        Assert.Equal(HttpStatusCode.OK, (await i.Flow.ChangeAsync(i.Applicant, await i.Flow.SlotAsync(hour: 15))).StatusCode);
        await FoundationTests.AssertErrorAsync(
            await i.Flow.SendAsync(i.Interviewer, HttpMethod.Put, $"/api/evaluations/{id}", Scores()),
            HttpStatusCode.Forbidden, EvaluationAccess.EvaluationForbidden);
    }

    [Fact]
    public async Task Reading_ManagerSeesSubmitted_InterviewerOnlyOwn_RecruiterOnlyWithAGrant()
    {
        var i = await InterviewAsync();
        var mine = await EvaluateAsync(i, Scores((i.Communication, 4), (i.Skills, 7)));
        Assert.Equal(HttpStatusCode.OK,
            (await i.Flow.SendAsync(i.Interviewer, HttpMethod.Post, $"/api/evaluations/{mine}/submit")).StatusCode);
        var (colleague, colleagueEmail, colleaguePermission) = await i.Flow.GrantAsync("INTERVIEWER");
        await i.Flow.AssignAsync(i.SlotId, colleaguePermission);
        var draftResponse = await i.Flow.SendAsync(colleague, HttpMethod.Post,
            $"/api/applications/{i.Applicant.Id}/evaluations", Scores((i.Communication, 2)));
        Assert.Equal(HttpStatusCode.Created, draftResponse.StatusCode);
        var (recruiter, _, recruiterPermission) = await i.Flow.GrantAsync("RECRUITER");
        var url = $"/api/applications/{i.Applicant.Id}/evaluations";

        var manager = await i.Flow.JsonAsync(i.Flow.Manager, url);
        var colleagueView = await i.Flow.JsonAsync(colleague, url);
        var recruiterBefore = await i.Flow.SendAsync(recruiter, HttpMethod.Get, url);
        var applicantPublic = await i.Flow.PublicAsync(i.Applicant, HttpMethod.Get, "/api/public/my-application");

        var submitted = Assert.Single(manager.EnumerateArray());
        Assert.Equal(mine, submitted.GetProperty("id").GetGuid());
        Assert.False(submitted.GetProperty("isMine").GetBoolean());
        var own = Assert.Single(colleagueView.EnumerateArray());
        Assert.Equal(colleagueEmail, own.GetProperty("interviewerEmail").GetString());
        Assert.Equal("DRAFT", own.GetProperty("status").GetString());
        await FoundationTests.AssertErrorAsync(recruiterBefore, HttpStatusCode.Forbidden, EvaluationAccess.EvaluationForbidden);
        var publicBody = await applicantPublic.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Nhận xét nội bộ", publicBody);
        Assert.DoesNotContain("score", publicBody, StringComparison.OrdinalIgnoreCase);

        // Grant → the recruiter reads submitted evaluations; revoke → 403 again on the very next call.
        var grant = await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Post,
            $"/api/campaigns/{i.Flow.CampaignId}/evaluation-viewers", new { permissionId = recruiterPermission });
        Assert.Equal(HttpStatusCode.Created, grant.StatusCode);
        var grantId = (await grant.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var duplicate = await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Post,
            $"/api/campaigns/{i.Flow.CampaignId}/evaluation-viewers", new { permissionId = recruiterPermission });
        await FoundationTests.AssertErrorAsync(duplicate, HttpStatusCode.Conflict, EvaluationService.ViewerExists);
        Assert.Single((await i.Flow.JsonAsync(recruiter, url)).EnumerateArray());

        Assert.Equal(HttpStatusCode.NoContent, (await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Delete,
            $"/api/campaigns/{i.Flow.CampaignId}/evaluation-viewers/{grantId}")).StatusCode);
        await FoundationTests.AssertErrorAsync(await i.Flow.SendAsync(recruiter, HttpMethod.Get, url),
            HttpStatusCode.Forbidden, EvaluationAccess.EvaluationForbidden);
        var viewers = await i.Flow.JsonAsync(i.Flow.Manager, $"/api/campaigns/{i.Flow.CampaignId}/evaluation-viewers");
        Assert.Equal("REVOKED", Assert.Single(viewers.EnumerateArray()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task ViewerGrant_OnlyForAnActiveRecruiterOfTheClub_AndStopsWhenTheRecruiterIsRevoked()
    {
        var i = await InterviewAsync();
        var (_, _, interviewerPermission) = await i.Flow.GrantAsync("INTERVIEWER");
        var (recruiter, _, recruiterPermission) = await i.Flow.GrantAsync("RECRUITER");
        var viewersUrl = $"/api/campaigns/{i.Flow.CampaignId}/evaluation-viewers";

        var wrongRole = await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Post, viewersUrl,
            new { permissionId = interviewerPermission });
        var byRecruiter = await i.Flow.SendAsync(recruiter, HttpMethod.Post, viewersUrl,
            new { permissionId = recruiterPermission });
        await FoundationTests.AssertErrorAsync(wrongRole, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        await FoundationTests.AssertErrorAsync(byRecruiter, HttpStatusCode.Forbidden, "CLUB_PERMISSION_REQUIRED");

        Assert.Equal(HttpStatusCode.Created, (await i.Flow.SendAsync(i.Flow.Manager, HttpMethod.Post, viewersUrl,
            new { permissionId = recruiterPermission })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await i.Flow.SendAsync(recruiter, HttpMethod.Get,
            $"/api/campaigns/{i.Flow.CampaignId}/interview-summary")).StatusCode);

        await i.Flow.RevokeAsync(recruiterPermission);
        await FoundationTests.AssertErrorAsync(await i.Flow.SendAsync(recruiter, HttpMethod.Get,
            $"/api/campaigns/{i.Flow.CampaignId}/interview-summary"), HttpStatusCode.Forbidden, "PERMISSION_REVOKED");
    }
}
