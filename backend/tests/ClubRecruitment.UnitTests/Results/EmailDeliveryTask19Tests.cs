using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Email;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests.Results;

public class EmailDeliveryTask19Tests
{
    private sealed class StubUserContext(Guid? userId = null) : ICurrentUserContext
    {
        public Guid? UserId => userId;
    }

    private sealed class ToggleSmtpTransport : ISmtpTransport
    {
        public bool ShouldFail { get; set; } = true;
        public int SentCount { get; private set; }

        public Task<EmailSendOutcome> SendRawEmailAsync(
            string recipientEmail,
            string subject,
            string body,
            CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                return Task.FromResult(new EmailSendOutcome(false, "SMTP timeout"));
            }

            SentCount++;
            return Task.FromResult(new EmailSendOutcome(true, null));
        }
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task EmailDeliveryTracking_RecordsFailures_RetriesSafely_AndPreventsDuplicateSends()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var manager = new AppUser
        {
            Id = Guid.NewGuid(), Email = "mgr@fcode.edu.vn", NormalizedEmail = "MGR@FCODE.EDU.VN",
            UserName = "mgr@fcode.edu.vn", NormalizedUserName = "MGR@FCODE.EDU.VN", FullName = "Mgr", IsActive = true
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(), ClubId = club.Id, Title = "Fall 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-5), CloseAtUtc = DateTime.UtcNow.AddDays(5),
            Status = CampaignStatus.PUBLISHED, TermsVersion = "v1", CreatedByUserId = manager.Id
        };
        var app = new ApplicantEntity
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, FullName = "Candidate Email", StudentCode = "SE270001",
            NormalizedStudentCode = "SE270001", Major = "SE", Semester = "K20", Email = "mail@fpt.edu.vn",
            NormalizedEmail = "MAIL@FPT.EDU.VN", PhoneNumber = "0900", FacebookUrl = "https://facebook.com/m",
            AcceptedTermsText = "Accepted", TermsVersion = "v1", AcceptedTermsAtUtc = DateTime.UtcNow, SubmittedAtUtc = DateTime.UtcNow
        };

        db.Clubs.Add(club);
        db.Users.Add(manager);
        db.ClubUserPermissions.Add(new ClubUserPermission
        {
            ClubId = club.Id, UserId = manager.Id, Email = manager.Email!, NormalizedEmail = manager.NormalizedEmail!,
            Role = ClubRole.CLUB_MANAGER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
        });
        db.RecruitmentCampaigns.Add(campaign);
        db.Applications.Add(app);
        await db.SaveChangesAsync();

        var transport = new ToggleSmtpTransport { ShouldFail = true };
        var emailService = new TrackedApplicantEmailService(db, transport, "http://localhost:3000");

        // 1. Initial send fails -> recorded as FAILED in EmailDeliveries
        var out1 = await emailService.SendFinalResultAsync(
            club.Id, app.Id, app.Email, app.FullName, club.Name, campaign.Title,
            isPassed: true, deduplicationKey: $"final:{app.Id}");
        Assert.False(out1.Succeeded);

        var delivery = await db.EmailDeliveries.SingleAsync();
        Assert.Equal(EmailDeliveryStatus.FAILED, delivery.Status);
        Assert.Equal(1, delivery.AttemptCount);
        Assert.Equal(EmailTemplateType.FINAL_RESULT, delivery.TemplateType);

        // 2. Transport recovers -> Retry succeeds and transitions to SENT
        transport.ShouldFail = false;
        var deliveryMgmt = new EmailDeliveryService(db, new StubUserContext(manager.Id), emailService);
        var retried = await deliveryMgmt.RetryDeliveryAsync(delivery.Id);
        Assert.Equal(EmailDeliveryStatus.SENT, retried.Status);
        Assert.Equal(2, retried.AttemptCount);
        Assert.Equal(1, transport.SentCount);

        // 3. Re-retrying or re-sending with same DeduplicationKey MUST NOT send duplicate email!
        var retriedAgain = await deliveryMgmt.RetryDeliveryAsync(delivery.Id);
        Assert.Equal(EmailDeliveryStatus.SENT, retriedAgain.Status);
        Assert.Equal(1, transport.SentCount);

        var outDup = await emailService.SendFinalResultAsync(
            club.Id, app.Id, app.Email, app.FullName, club.Name, campaign.Title,
            isPassed: true, deduplicationKey: $"final:{app.Id}");
        Assert.True(outDup.Succeeded);
        Assert.Equal(1, transport.SentCount);
    }
}
