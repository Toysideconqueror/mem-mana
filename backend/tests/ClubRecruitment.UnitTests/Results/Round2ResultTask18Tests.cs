using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.DTOs.Results;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests.Results;

public class Round2ResultTask18Tests
{
    private sealed class MutableUserContext(Guid? userId = null) : ICurrentUserContext
    {
        public Guid? UserId { get; set; } = userId;
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task Round2Lifecycle_AggregatesOnlyPermittedEvaluations_PublishesManualDecision_AndAuditsPublishedOverrides()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var manager = new AppUser
        {
            Id = Guid.NewGuid(), Email = "mgr@fcode.edu.vn", NormalizedEmail = "MGR@FCODE.EDU.VN",
            UserName = "mgr@fcode.edu.vn", NormalizedUserName = "MGR@FCODE.EDU.VN", FullName = "Mgr", IsActive = true
        };
        var recruiter = new AppUser
        {
            Id = Guid.NewGuid(), Email = "rec@fcode.edu.vn", NormalizedEmail = "REC@FCODE.EDU.VN",
            UserName = "rec@fcode.edu.vn", NormalizedUserName = "REC@FCODE.EDU.VN", FullName = "Rec", IsActive = true
        };
        var interviewer = new AppUser
        {
            Id = Guid.NewGuid(), Email = "int@fcode.edu.vn", NormalizedEmail = "INT@FCODE.EDU.VN",
            UserName = "int@fcode.edu.vn", NormalizedUserName = "INT@FCODE.EDU.VN", FullName = "Int", IsActive = true
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(), ClubId = club.Id, Title = "Fall 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-5), CloseAtUtc = DateTime.UtcNow.AddDays(-1),
            Status = CampaignStatus.CLOSED, TermsVersion = "v1", CreatedByUserId = manager.Id
        };
        var round1 = new CampaignRound
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, RoundType = CampaignRoundType.SCREENING,
            RoundOrder = 1, Title = "Screening"
        };
        var round2 = new CampaignRound
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, RoundType = CampaignRoundType.INTERVIEW,
            RoundOrder = 2, Title = "Interview"
        };
        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(1), EndAtUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
            Mode = InterviewMode.ONLINE, LocationOrLink = "https://meet.google.com/r2",
            Capacity = 3, Status = InterviewSlotStatus.OPEN, CreatedByUserId = manager.Id
        };
        var app = new ApplicantEntity
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, FullName = "Candidate Z", StudentCode = "SE260001",
            NormalizedStudentCode = "SE260001", Major = "SE", Semester = "K20", Email = "z@fpt.edu.vn",
            NormalizedEmail = "Z@FPT.EDU.VN", PhoneNumber = "0900", FacebookUrl = "https://facebook.com/z",
            AcceptedTermsText = "Accepted", TermsVersion = "v1", AcceptedTermsAtUtc = DateTime.UtcNow, SubmittedAtUtc = DateTime.UtcNow
        };
        var eval = new InterviewEvaluation
        {
            Id = Guid.NewGuid(), ApplicationId = app.Id, SlotId = slot.Id, InterviewerUserId = interviewer.Id,
            Status = EvaluationStatus.SUBMITTED, TotalWeightedScore = 18m, OverallComment = "Strong", SubmittedAtUtc = DateTime.UtcNow
        };

        db.Clubs.Add(club);
        db.Users.AddRange(manager, recruiter, interviewer);
        db.ClubUserPermissions.AddRange(
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = manager.Id, Email = manager.Email!, NormalizedEmail = manager.NormalizedEmail!,
                Role = ClubRole.CLUB_MANAGER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = recruiter.Id, Email = recruiter.Email!, NormalizedEmail = recruiter.NormalizedEmail!,
                Role = ClubRole.RECRUITER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            });
        db.RecruitmentCampaigns.Add(campaign);
        db.CampaignRounds.AddRange(round1, round2);
        db.InterviewSlots.Add(slot);
        db.Applications.Add(app);
        db.InterviewEvaluations.Add(eval);
        await db.SaveChangesAsync();

        var ctx = new MutableUserContext(recruiter.Id);
        var resultService = new ResultService(db, ctx);

        // Ungranted recruiter sees 0 permitted evaluations in summary, no auto decision
        var recSummaryBeforeGrant = await resultService.GetRound2AggregationAsync(campaign.Id);
        Assert.Equal(0, recSummaryBeforeGrant[0].PermittedSubmittedEvaluationCount);
        Assert.Null(recSummaryBeforeGrant[0].Decision);

        // Manager sees all submitted evaluations (1, avg = 18m)
        ctx.UserId = manager.Id;
        var mgrSummary = await resultService.GetRound2AggregationAsync(campaign.Id);
        Assert.Equal(1, mgrSummary[0].PermittedSubmittedEvaluationCount);
        Assert.Equal(18m, mgrSummary[0].AverageWeightedScore);

        // Recruiter records FAIL and publishes
        ctx.UserId = recruiter.Id;
        var recorded = await resultService.RecordRound2DecisionAsync(
            app.Id,
            new RecordRound2DecisionRequest(RoundDecision.FAIL, "Initial review"));
        Assert.False(recorded.IsPublished);

        var pubSummary = await resultService.PublishRound2ResultsAsync(campaign.Id);
        Assert.Equal(1, pubSummary.PublishedCount);

        // Recruiter CANNOT override already-published result -> ForbiddenException!
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            resultService.OverridePublishedResultAsync(
                recorded.Id,
                new OverridePublishedResultRequest(RoundDecision.PASS, "Appeal approved")));

        // Manager overrides published result WITH mandatory reason -> creates RoundResultHistory!
        ctx.UserId = manager.Id;
        await Assert.ThrowsAsync<BadRequestException>(() =>
            resultService.OverridePublishedResultAsync(
                recorded.Id,
                new OverridePublishedResultRequest(RoundDecision.PASS, "   ")));

        var overridden = await resultService.OverridePublishedResultAsync(
            recorded.Id,
            new OverridePublishedResultRequest(RoundDecision.PASS, "Appeal approved after committee review"));
        Assert.Equal(RoundDecision.PASS, overridden.Decision);

        var histories = await db.RoundResultHistories.Where(h => h.RoundResultId == recorded.Id).ToListAsync();
        Assert.Single(histories);
        Assert.Equal(RoundDecision.FAIL, histories[0].PreviousDecision);
        Assert.Equal(RoundDecision.PASS, histories[0].NewDecision);
        Assert.Equal("Appeal approved after committee review", histories[0].Reason);
    }
}
