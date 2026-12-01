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

public class BookingTask14Tests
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
    public async Task BookSlotAsync_VerifiesTokenPassInvitationCapacity_AndPreventsMultipleActiveBookings()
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
        var slotCap1 = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(3), EndAtUtc = DateTime.UtcNow.AddDays(3).AddHours(1),
            Mode = InterviewMode.ONLINE, LocationOrLink = "https://meet.google.com/cap1",
            Capacity = 1, Status = InterviewSlotStatus.OPEN, CreatedByUserId = staff.Id
        };
        var slot2 = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(4), EndAtUtc = DateTime.UtcNow.AddDays(4).AddHours(1),
            Mode = InterviewMode.OFFLINE, LocationOrLink = "Room 101",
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
            var rawToken = $"tok-{code}-123456";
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
        db.InterviewSlots.AddRange(slotCap1, slot2);
        var (_, token1) = SeedInvitedPass("SE220001");
        var (_, token2) = SeedInvitedPass("SE220002");
        await db.SaveChangesAsync();

        var service = new BookingService(db, new StubUserContext());

        // Applicant 1 books slotCap1 -> succeeds
        var b1 = await service.BookSlotAsync(token1, new CreateBookingRequest(slotCap1.Id));
        Assert.Equal(BookingStatus.ACTIVE, b1.Status);

        // Applicant 1 tries to create a second ACTIVE booking -> rejected
        var dupEx = await Assert.ThrowsAsync<ConflictException>(() =>
            service.BookSlotAsync(token1, new CreateBookingRequest(slot2.Id)));
        Assert.Equal("ACTIVE_BOOKING_ALREADY_EXISTS", dupEx.ErrorCode);

        // Applicant 2 tries to book full slotCap1 -> rejected with SLOT_FULL
        var fullEx = await Assert.ThrowsAsync<ConflictException>(() =>
            service.BookSlotAsync(token2, new CreateBookingRequest(slotCap1.Id)));
        Assert.Equal("SLOT_FULL", fullEx.ErrorCode);
    }
}
