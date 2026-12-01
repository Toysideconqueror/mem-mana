using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests.Bookings;

public class BookingRescheduleTask15Tests
{
    private sealed class StubUserContext(Guid? userId = null) : ICurrentUserContext
    {
        public Guid? UserId => userId;
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task RescheduleSlotAsync_PreservesOldBookingOnFailure_RecordsHistory_AndHandlesIdempotency()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var staff = new AppUser
        {
            Id = Guid.NewGuid(), Email = "rec@fcode.edu.vn", NormalizedEmail = "REC@FCODE.EDU.VN",
            UserName = "rec@fcode.edu.vn", NormalizedUserName = "REC@FCODE.EDU.VN", FullName = "Rec", IsActive = true
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(), ClubId = club.Id, Title = "Fall 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-5), CloseAtUtc = DateTime.UtcNow.AddDays(-1),
            Status = CampaignStatus.CLOSED, TermsVersion = "v1", CreatedByUserId = staff.Id
        };
        var screeningRound = new CampaignRound
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, RoundType = CampaignRoundType.SCREENING,
            RoundOrder = 1, Title = "Screening"
        };
        var slotOld = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(3), EndAtUtc = DateTime.UtcNow.AddDays(3).AddHours(1),
            Mode = InterviewMode.ONLINE, LocationOrLink = "https://meet.google.com/old",
            Capacity = 2, Status = InterviewSlotStatus.OPEN, CreatedByUserId = staff.Id
        };
        var slotFull = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(4), EndAtUtc = DateTime.UtcNow.AddDays(4).AddHours(1),
            Mode = InterviewMode.ONLINE, LocationOrLink = "https://meet.google.com/full",
            Capacity = 1, Status = InterviewSlotStatus.OPEN, CreatedByUserId = staff.Id
        };
        var slotNew = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(5), EndAtUtc = DateTime.UtcNow.AddDays(5).AddHours(1),
            Mode = InterviewMode.OFFLINE, LocationOrLink = "Room 302",
            Capacity = 2, Status = InterviewSlotStatus.OPEN, CreatedByUserId = staff.Id
        };

        (ApplicantEntity App, string Token) SeedInvitedPass(string code)
        {
            var app = new ApplicantEntity
            {
                Id = Guid.NewGuid(), CampaignId = campaign.Id, FullName = code, StudentCode = code,
                NormalizedStudentCode = code, Major = "SE", Semester = "K20", Email = $"{code}@fpt.edu.vn",
                NormalizedEmail = $"{code}@FPT.EDU.VN", PhoneNumber = "0900", FacebookUrl = "https://facebook.com/x",
                AcceptedTermsText = "Accepted", TermsVersion = "v1", AcceptedTermsAtUtc = DateTime.UtcNow, SubmittedAtUtc = DateTime.UtcNow
            };
            var rawToken = $"tok-{code}-999999";
            db.Applications.Add(app);
            db.ApplicationAccessTokens.Add(new ApplicationAccessToken
            {
                ApplicationId = app.Id,
                TokenHash = ClubRecruitment.Application.Common.Utilities.ApplicationTokenHelper.ComputeSha256Hex(rawToken),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
            });
            db.RoundResults.Add(new RoundResult
            {
                ApplicationId = app.Id, CampaignRoundId = screeningRound.Id,
                Decision = RoundDecision.PASS, DecidedByUserId = staff.Id, DecidedAtUtc = DateTime.UtcNow,
                IsPublished = true, PublishedByUserId = staff.Id, PublishedAtUtc = DateTime.UtcNow
            });
            db.InterviewInvitations.Add(new InterviewInvitation
            {
                ApplicationId = app.Id, CampaignId = campaign.Id,
                BookingDeadlineUtc = DateTime.UtcNow.AddDays(2), Status = InvitationStatus.ACTIVE,
                InvitedByUserId = staff.Id, InvitedAtUtc = DateTime.UtcNow
            });
            return (app, rawToken);
        }

        db.Clubs.Add(club);
        db.Users.Add(staff);
        db.RecruitmentCampaigns.Add(campaign);
        db.CampaignRounds.Add(screeningRound);
        db.InterviewSlots.AddRange(slotOld, slotFull, slotNew);
        var (app1, token1) = SeedInvitedPass("SE230001");
        var (_, token2) = SeedInvitedPass("SE230002");
        await db.SaveChangesAsync();

        var service = new BookingService(db, new StubUserContext());

        var initial = await service.BookSlotAsync(token1, new CreateBookingRequest(slotOld.Id));
        await service.BookSlotAsync(token2, new CreateBookingRequest(slotFull.Id));

        // 1. Reschedule to FULL slot fails -> old booking remains intact on slotOld!
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.RescheduleSlotAsync(token1, new RescheduleBookingRequest(slotFull.Id, "Busy", "idem-fail")));

        var currentAfterFail = await db.InterviewBookings.SingleAsync(b => b.Id == initial.Id);
        Assert.Equal(slotOld.Id, currentAfterFail.SlotId);
        Assert.Equal(BookingStatus.ACTIVE, currentAfterFail.Status);

        // 2. Valid reschedule to slotNew -> updates SlotId, records BookingHistory with OldSlotId, NewSlotId, ActorType
        var rescheduled = await service.RescheduleSlotAsync(
            token1,
            new RescheduleBookingRequest(slotNew.Id, "Class schedule conflict", "idem-ok-1"));

        Assert.Equal(slotNew.Id, rescheduled.SlotId);
        var histories = await db.BookingHistories.Where(h => h.BookingId == initial.Id).ToListAsync();
        Assert.Single(histories);
        Assert.Equal(slotOld.Id, histories[0].OldSlotId);
        Assert.Equal(slotNew.Id, histories[0].NewSlotId);
        Assert.Equal(BookingActorType.APPLICANT, histories[0].ActorType);

        // 3. Repeated request with same IdempotencyKey does NOT create extra history or throw!
        var repeated = await service.RescheduleSlotAsync(
            token1,
            new RescheduleBookingRequest(slotNew.Id, "Class schedule conflict", "idem-ok-1"));
        Assert.Equal(slotNew.Id, repeated.SlotId);
        Assert.Single(await db.BookingHistories.Where(h => h.BookingId == initial.Id).ToListAsync());
    }
}
