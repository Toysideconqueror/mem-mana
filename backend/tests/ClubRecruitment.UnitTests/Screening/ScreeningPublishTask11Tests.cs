using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Screening;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests.Screening;

public class ScreeningPublishTask11Tests
{
    private sealed class StubUserContext(Guid? userId = null) : ICurrentUserContext
    {
        public Guid? UserId => userId;
    }

    private sealed class SelectiveFailingEmailService : IApplicantEmailService
    {
        public Dictionary<string, (bool Passed, string Token)> SentRound1 { get; } = new();

        public Task<EmailSendOutcome> SendApplicationSubmittedAsync(
            Guid clubId, Guid applicationId, string recipientEmail, string applicantName,
            string clubName, string campaignTitle, string rawLookupToken, CancellationToken cancellationToken = default)
            => Task.FromResult(new EmailSendOutcome(true, null));

        public Task<EmailSendOutcome> SendRound1ResultAsync(
            Guid clubId, Guid applicationId, string recipientEmail, string applicantName,
            string clubName, string campaignTitle, bool isPassed, DateTime? bookingDeadlineUtc,
            string rawLookupToken, string deduplicationKey, CancellationToken cancellationToken = default)
        {
            if (recipientEmail.Contains("failmail"))
            {
                return Task.FromResult(new EmailSendOutcome(false, "Mailbox unreachable"));
            }

            SentRound1[recipientEmail] = (isPassed, rawLookupToken);
            return Task.FromResult(new EmailSendOutcome(true, null));
        }

        public Task<EmailSendOutcome> SendBookingConfirmationAsync(
            Guid clubId, Guid applicationId, string recipientEmail, string applicantName,
            string clubName, string campaignTitle, DateTime slotStartUtc, DateTime slotEndUtc,
            string mode, string locationOrLink, bool isRescheduled, string deduplicationKey,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new EmailSendOutcome(true, null));

        public Task<EmailSendOutcome> SendFinalResultAsync(
            Guid clubId, Guid applicationId, string recipientEmail, string applicantName,
            string clubName, string campaignTitle, bool isPassed, string deduplicationKey,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new EmailSendOutcome(true, null));
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task PublishRound1Results_CreatesInvitationForPass_RecordsEmailFailureWithoutLosingDecision()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var recruiter = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "recruiter@fcode.edu.vn",
            NormalizedEmail = "RECRUITER@FCODE.EDU.VN",
            UserName = "recruiter@fcode.edu.vn",
            NormalizedUserName = "RECRUITER@FCODE.EDU.VN",
            FullName = "Recruiter",
            IsActive = true
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = club.Id,
            Title = "Fall 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-5),
            CloseAtUtc = DateTime.UtcNow.AddDays(-1),
            Status = CampaignStatus.CLOSED,
            TermsVersion = "v1",
            CreatedByUserId = recruiter.Id
        };
        var screeningRound = new CampaignRound
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            RoundType = CampaignRoundType.SCREENING,
            RoundOrder = 1,
            Title = "Screening"
        };

        ApplicantEntity MakeApp(string code, string email) => new()
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            FullName = code,
            StudentCode = code,
            NormalizedStudentCode = code,
            Major = "SE",
            Semester = "K20",
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            PhoneNumber = "0900000000",
            FacebookUrl = "https://facebook.com/" + code,
            AcceptedTermsText = "Accepted",
            TermsVersion = "v1",
            AcceptedTermsAtUtc = DateTime.UtcNow,
            SubmittedAtUtc = DateTime.UtcNow
        };

        var passApp = MakeApp("SE200010", "pass@fpt.edu.vn");
        var passEmailFailApp = MakeApp("SE200011", "failmail@fpt.edu.vn");
        var rejectApp = MakeApp("SE200012", "reject@fpt.edu.vn");

        db.Clubs.Add(club);
        db.Users.Add(recruiter);
        db.ClubUserPermissions.Add(new ClubUserPermission
        {
            ClubId = club.Id,
            UserId = recruiter.Id,
            Email = recruiter.Email!,
            NormalizedEmail = recruiter.NormalizedEmail!,
            Role = ClubRole.RECRUITER,
            Status = ClubPermissionStatus.ACTIVE,
            GrantedByUserId = recruiter.Id,
            GrantedAtUtc = DateTime.UtcNow
        });
        db.RecruitmentCampaigns.Add(campaign);
        db.CampaignRounds.Add(screeningRound);
        db.Applications.AddRange(passApp, passEmailFailApp, rejectApp);
        await db.SaveChangesAsync();

        var emailSvc = new SelectiveFailingEmailService();
        var screeningSvc = new ScreeningService(db, new StubUserContext(recruiter.Id), emailSvc);

        await screeningSvc.RecordScreeningDecisionAsync(passApp.Id, new RecordScreeningDecisionRequest(RoundDecision.PASS, null));
        await screeningSvc.RecordScreeningDecisionAsync(passEmailFailApp.Id, new RecordScreeningDecisionRequest(RoundDecision.PASS, null));
        await screeningSvc.RecordScreeningDecisionAsync(rejectApp.Id, new RecordScreeningDecisionRequest(RoundDecision.FAIL, null));

        var deadline = DateTime.UtcNow.AddDays(3);
        var summary = await screeningSvc.PublishScreeningResultsAsync(
            campaign.Id,
            new PublishScreeningResultsRequest(deadline));

        Assert.Equal(3, summary.PublishedCount);
        Assert.Equal(2, summary.InvitedCount);
        Assert.Equal(1, summary.EmailFailedCount);

        // Both PASS applicants still have InterviewInvitation saved even though 1 email failed!
        Assert.Equal(2, await db.InterviewInvitations.CountAsync());
        var failedInvitation = await db.InterviewInvitations.SingleAsync(i => i.ApplicationId == passEmailFailApp.Id);
        Assert.False(failedInvitation.EmailSent);
        Assert.Equal("Mailbox unreachable", failedInvitation.EmailError);

        // Lookup token sent to pass@fpt.edu.vn reports CanBookInterview = true!
        var passToken = emailSvc.SentRound1["pass@fpt.edu.vn"].Token;
        var appSvc = new ApplicationService(db, new StubUserContext(null));
        var passLookup = await appSvc.LookupApplicationByTokenAsync(passToken);
        Assert.True(passLookup.CanBookInterview);
        Assert.Equal("INTERVIEW_INVITED", passLookup.CurrentStage);

        // Lookup token sent to reject@fpt.edu.vn reports CanBookInterview = false!
        var rejectToken = emailSvc.SentRound1["reject@fpt.edu.vn"].Token;
        var rejectLookup = await appSvc.LookupApplicationByTokenAsync(rejectToken);
        Assert.False(rejectLookup.CanBookInterview);
        Assert.Equal("ROUND1_FAILED", rejectLookup.CurrentStage);
    }
}
