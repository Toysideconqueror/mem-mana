using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.DTOs.Calendar;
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

public class CalendarTask20Tests
{
    private sealed class StubUserContext(Guid? userId = null) : ICurrentUserContext
    {
        public Guid? UserId => userId;
    }

    private sealed class FakeGoogleCalendarClient : IGoogleCalendarClient
    {
        public bool ShouldFail { get; set; } = true;
        public int CreateCalls { get; private set; }
        public int UpdateCalls { get; private set; }
        public int CancelCalls { get; private set; }

        public Task<CalendarRemoteOutcome> UpsertSlotEventAsync(
            string googleCalendarId,
            string? existingExternalEventId,
            string summary,
            string description,
            DateTime startAtUtc,
            DateTime endAtUtc,
            bool autoCreateMeet,
            string fallbackLocationOrLink,
            IReadOnlyList<string> attendeeEmails,
            string deduplicationKey,
            CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                return Task.FromResult(new CalendarRemoteOutcome(false, existingExternalEventId, null, "Google API 503"));
            }

            if (string.IsNullOrWhiteSpace(existingExternalEventId))
            {
                CreateCalls++;
                return Task.FromResult(new CalendarRemoteOutcome(
                    true,
                    "gcal-event-001",
                    autoCreateMeet ? "https://meet.google.com/auto-generated" : fallbackLocationOrLink,
                    null));
            }

            UpdateCalls++;
            return Task.FromResult(new CalendarRemoteOutcome(
                true,
                existingExternalEventId,
                autoCreateMeet ? "https://meet.google.com/auto-generated" : fallbackLocationOrLink,
                null));
        }

        public Task<CalendarRemoteOutcome> CancelSlotEventAsync(
            string googleCalendarId,
            string externalEventId,
            CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                return Task.FromResult(new CalendarRemoteOutcome(false, externalEventId, null, "Google API 503"));
            }

            CancelCalls++;
            return Task.FromResult(new CalendarRemoteOutcome(true, externalEventId, null, null));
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
    public async Task GoogleCalendarSync_FailureDoesNotLoseBooking_RetryReusesSingleRecord_AndSupportsMeetAndCancel()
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
            OpenAtUtc = DateTime.UtcNow.AddDays(-5), CloseAtUtc = DateTime.UtcNow.AddDays(-1),
            Status = CampaignStatus.CLOSED, TermsVersion = "v1", CreatedByUserId = manager.Id
        };
        var round1 = new CampaignRound
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, RoundType = CampaignRoundType.SCREENING,
            RoundOrder = 1, Title = "Screening"
        };
        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(3), EndAtUtc = DateTime.UtcNow.AddDays(3).AddHours(1),
            Mode = InterviewMode.ONLINE, LocationOrLink = "https://manual-link.example/room1",
            Capacity = 3, Status = InterviewSlotStatus.OPEN, CreatedByUserId = manager.Id
        };
        var app = new ApplicantEntity
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, FullName = "Candidate Cal", StudentCode = "SE280001",
            NormalizedStudentCode = "SE280001", Major = "SE", Semester = "K20", Email = "cal@fpt.edu.vn",
            NormalizedEmail = "CAL@FPT.EDU.VN", PhoneNumber = "0900", FacebookUrl = "https://facebook.com/c",
            AcceptedTermsText = "Accepted", TermsVersion = "v1", AcceptedTermsAtUtc = DateTime.UtcNow, SubmittedAtUtc = DateTime.UtcNow
        };
        var rawToken = "cal-token-123456";

        db.Clubs.Add(club);
        db.Users.Add(manager);
        db.ClubUserPermissions.Add(new ClubUserPermission
        {
            ClubId = club.Id, UserId = manager.Id, Email = manager.Email!, NormalizedEmail = manager.NormalizedEmail!,
            Role = ClubRole.CLUB_MANAGER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
        });
        db.RecruitmentCampaigns.Add(campaign);
        db.CampaignRounds.Add(round1);
        db.InterviewSlots.Add(slot);
        db.Applications.Add(app);
        db.ApplicationAccessTokens.Add(new ApplicationAccessToken
        {
            ApplicationId = app.Id,
            TokenHash = ClubRecruitment.Application.Common.Utilities.ApplicationTokenHelper.ComputeSha256Hex(rawToken),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        });
        db.RoundResults.Add(new RoundResult
        {
            ApplicationId = app.Id, CampaignRoundId = round1.Id,
            Decision = RoundDecision.PASS, DecidedByUserId = manager.Id, DecidedAtUtc = DateTime.UtcNow,
            IsPublished = true, PublishedByUserId = manager.Id, PublishedAtUtc = DateTime.UtcNow
        });
        db.InterviewInvitations.Add(new InterviewInvitation
        {
            ApplicationId = app.Id, CampaignId = campaign.Id,
            BookingDeadlineUtc = DateTime.UtcNow.AddDays(2), Status = InvitationStatus.ACTIVE,
            InvitedByUserId = manager.Id, InvitedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var fakeGoogle = new FakeGoogleCalendarClient { ShouldFail = true };
        var calService = new CalendarSyncService(db, new StubUserContext(manager.Id), fakeGoogle);

        // Configure Club Calendar with AutoCreateGoogleMeet = true
        await calService.UpsertClubCalendarConfigAsync(
            club.Id,
            new UpsertClubCalendarConfigRequest("club-calendar@group.calendar.google.com", SyncEnabled: true, AutoCreateGoogleMeet: true, null));

        // Book slot while Google API is failing (503) -> Booking STILL succeeds, CalendarSyncEvent is FAILED!
        var bookingService = new BookingService(db, new StubUserContext(null), emailService: null, calendarSyncService: calService);
        var booking = await bookingService.BookSlotAsync(rawToken, new CreateBookingRequest(slot.Id));
        Assert.Equal(BookingStatus.ACTIVE, booking.Status);

        var syncRecord = await db.CalendarSyncEvents.SingleAsync(e => e.SlotId == slot.Id);
        Assert.Equal(CalendarSyncStatus.FAILED, syncRecord.Status);
        Assert.Equal("Google API 503", syncRecord.LastError);

        // Google recovers -> Retry creates 1 external event & Meet link; second sync updates existing event (CreateCalls stays 1!)
        fakeGoogle.ShouldFail = false;
        var retried = await calService.RetrySyncEventAsync(syncRecord.Id);
        Assert.Equal(CalendarSyncStatus.SUCCESS, retried.Status);
        Assert.Equal("gcal-event-001", retried.ExternalEventId);
        Assert.Equal("https://meet.google.com/auto-generated", retried.MeetLink);
        Assert.Equal(1, fakeGoogle.CreateCalls);

        var updatedAgain = await calService.SyncSlotAsync(slot.Id);
        Assert.Equal(CalendarSyncStatus.SUCCESS, updatedAgain.Status);
        Assert.Equal(1, fakeGoogle.CreateCalls);
        Assert.Equal(1, fakeGoogle.UpdateCalls);
        Assert.Equal(1, await db.CalendarSyncEvents.CountAsync());

        // Cancelling slot cancels external Google Calendar event safely
        var slotService = new InterviewSlotService(db, new StubUserContext(manager.Id), calService);
        await slotService.CancelSlotAsync(slot.Id);
        Assert.Equal(1, fakeGoogle.CancelCalls);
        var cancelledSync = await db.CalendarSyncEvents.SingleAsync(e => e.SlotId == slot.Id);
        Assert.Equal(CalendarSyncStatus.CANCELLED, cancelledSync.Status);
    }
}
