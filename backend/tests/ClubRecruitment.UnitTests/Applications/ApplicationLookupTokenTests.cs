using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.Applications;

public class ApplicationLookupTokenTests
{
    private sealed class StubUserContext : ICurrentUserContext
    {
        public Guid? UserId => null;
    }

    private sealed class CapturingEmailService(bool shouldThrow = false) : IApplicantEmailService
    {
        public string? LastLookupToken { get; private set; }

        public Task<EmailSendOutcome> SendApplicationSubmittedAsync(
            Guid clubId,
            Guid applicationId,
            string recipientEmail,
            string applicantName,
            string clubName,
            string campaignTitle,
            string rawLookupToken,
            CancellationToken cancellationToken = default)
        {
            if (shouldThrow)
            {
                throw new InvalidOperationException("SMTP down");
            }

            LastLookupToken = rawLookupToken;
            return Task.FromResult(new EmailSendOutcome(true, null));
        }

        public Task<EmailSendOutcome> SendRound1ResultAsync(
            Guid clubId,
            Guid applicationId,
            string recipientEmail,
            string applicantName,
            string clubName,
            string campaignTitle,
            bool isPassed,
            DateTime? bookingDeadlineUtc,
            string rawLookupToken,
            string deduplicationKey,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new EmailSendOutcome(true, null));

        public Task<EmailSendOutcome> SendBookingConfirmationAsync(
            Guid clubId,
            Guid applicationId,
            string recipientEmail,
            string applicantName,
            string clubName,
            string campaignTitle,
            DateTime slotStartUtc,
            DateTime slotEndUtc,
            string mode,
            string locationOrLink,
            bool isRescheduled,
            string deduplicationKey,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new EmailSendOutcome(true, null));

        public Task<EmailSendOutcome> SendFinalResultAsync(
            Guid clubId,
            Guid applicationId,
            string recipientEmail,
            string applicantName,
            string clubName,
            string campaignTitle,
            bool isPassed,
            string deduplicationKey,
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
    public async Task SubmitIssuesHashedToken_EmailFailureDoesNotRollback_AndLookupValidatesToken()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "AI Club", Slug = "ai-club", IsActive = true };
        var creator = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "mgr@ai.edu.vn",
            NormalizedEmail = "MGR@AI.EDU.VN",
            UserName = "mgr@ai.edu.vn",
            NormalizedUserName = "MGR@AI.EDU.VN",
            FullName = "Mgr",
            IsActive = true
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = club.Id,
            Title = "Fall 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-1),
            CloseAtUtc = DateTime.UtcNow.AddDays(5),
            Status = CampaignStatus.PUBLISHED,
            TermsVersion = "v1",
            CreatedByUserId = creator.Id
        };

        db.Clubs.Add(club);
        db.Users.Add(creator);
        db.RecruitmentCampaigns.Add(campaign);
        await db.SaveChangesAsync();

        var emailService = new CapturingEmailService();
        var service = new ApplicationService(db, new StubUserContext(), emailService);

        var submitted = await service.SubmitApplicationAsync(new SubmitApplicationRequest(
            campaign.Id,
            "Pham Thi D",
            "SE190001",
            "AI",
            "Semester 3",
            "phamthid@fpt.edu.vn",
            "0912345678",
            "https://facebook.com/phamthid",
            AcceptedTerms: true));

        Assert.NotNull(emailService.LastLookupToken);
        var rawToken = emailService.LastLookupToken!;

        var storedToken = await db.ApplicationAccessTokens.SingleAsync(t => t.ApplicationId == submitted.ApplicationId);
        Assert.NotEqual(rawToken, storedToken.TokenHash);
        Assert.Equal(64, storedToken.TokenHash.Length);

        // Valid lookup succeeds with only public status fields
        var status = await service.LookupApplicationByTokenAsync(rawToken);
        Assert.Equal("AI Club", status.ClubName);
        Assert.Equal("Fall 2026", status.CampaignTitle);
        Assert.Equal("Pham Thi D", status.ApplicantFullName);
        Assert.Equal("SUBMITTED", status.CurrentStage);

        // Wrong token fails
        var wrongEx = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.LookupApplicationByTokenAsync("wrong-token-123"));
        Assert.Equal("INVALID_OR_EXPIRED_LOOKUP_TOKEN", wrongEx.ErrorCode);

        // Expired token fails
        storedToken.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-5);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.LookupApplicationByTokenAsync(rawToken));

        // Email failure does NOT lose submitted application
        var failingService = new ApplicationService(db, new StubUserContext(), new CapturingEmailService(shouldThrow: true));
        var submittedWhenEmailDown = await failingService.SubmitApplicationAsync(new SubmitApplicationRequest(
            campaign.Id,
            "Hoang Van E",
            "SE190002",
            "AI",
            "Semester 3",
            "hoangvane@fpt.edu.vn",
            "0988888888",
            "https://facebook.com/hoangvane",
            AcceptedTerms: true));

        Assert.True(await db.Applications.AnyAsync(a => a.Id == submittedWhenEmailDown.ApplicationId));
    }
}
