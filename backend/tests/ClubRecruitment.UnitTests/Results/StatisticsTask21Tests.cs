using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests.Results;

public class StatisticsTask21Tests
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
    public async Task GetCampaignStatisticsAsync_ReturnsChuaCoDuLieuWhenZeroDenominator_AndComputesExactCountsAndRates()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var manager = new AppUser
        {
            Id = Guid.NewGuid(), Email = "mgr@fcode.edu.vn", NormalizedEmail = "MGR@FCODE.EDU.VN",
            UserName = "mgr@fcode.edu.vn", NormalizedUserName = "MGR@FCODE.EDU.VN", FullName = "Mgr", IsActive = true
        };
        var emptyCampaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(), ClubId = club.Id, Title = "Empty 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-1), CloseAtUtc = DateTime.UtcNow.AddDays(5),
            Status = CampaignStatus.PUBLISHED, TermsVersion = "v1", CreatedByUserId = manager.Id
        };
        var activeCampaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(), ClubId = club.Id, Title = "Active 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-5), CloseAtUtc = DateTime.UtcNow.AddDays(-1),
            Status = CampaignStatus.CLOSED, TermsVersion = "v1", CreatedByUserId = manager.Id
        };
        var r1Empty = new CampaignRound { Id = Guid.NewGuid(), CampaignId = emptyCampaign.Id, RoundType = CampaignRoundType.SCREENING, RoundOrder = 1, Title = "R1" };
        var r2Empty = new CampaignRound { Id = Guid.NewGuid(), CampaignId = emptyCampaign.Id, RoundType = CampaignRoundType.INTERVIEW, RoundOrder = 2, Title = "R2" };
        var r1 = new CampaignRound { Id = Guid.NewGuid(), CampaignId = activeCampaign.Id, RoundType = CampaignRoundType.SCREENING, RoundOrder = 1, Title = "R1" };
        var r2 = new CampaignRound { Id = Guid.NewGuid(), CampaignId = activeCampaign.Id, RoundType = CampaignRoundType.INTERVIEW, RoundOrder = 2, Title = "R2" };
        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = activeCampaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(1), EndAtUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
            Mode = InterviewMode.OFFLINE, LocationOrLink = "R101", Capacity = 5, Status = InterviewSlotStatus.OPEN, CreatedByUserId = manager.Id
        };

        ApplicantEntity MakeApp(string code) => new()
        {
            Id = Guid.NewGuid(), CampaignId = activeCampaign.Id, FullName = code, StudentCode = code,
            NormalizedStudentCode = code, Major = "SE", Semester = "K20", Email = $"{code}@fpt.edu.vn",
            NormalizedEmail = $"{code}@FPT.EDU.VN", PhoneNumber = "0900", FacebookUrl = "https://facebook.com/s",
            AcceptedTermsText = "Accepted", TermsVersion = "v1", AcceptedTermsAtUtc = DateTime.UtcNow, SubmittedAtUtc = DateTime.UtcNow
        };

        var app1 = MakeApp("SE300001"); // R1 PASS, Invited, Booked, ATTENDED, R2 PASS
        var app2 = MakeApp("SE300002"); // R1 PASS, Invited, Booked, ABSENT, R2 FAIL
        var app3 = MakeApp("SE300003"); // R1 FAIL
        var app4 = MakeApp("SE300004"); // Pending R1

        db.Clubs.Add(club);
        db.Users.Add(manager);
        db.ClubUserPermissions.Add(new ClubUserPermission
        {
            ClubId = club.Id, UserId = manager.Id, Email = manager.Email!, NormalizedEmail = manager.NormalizedEmail!,
            Role = ClubRole.CLUB_MANAGER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
        });
        db.RecruitmentCampaigns.AddRange(emptyCampaign, activeCampaign);
        db.CampaignRounds.AddRange(r1Empty, r2Empty, r1, r2);
        db.InterviewSlots.Add(slot);
        db.Applications.AddRange(app1, app2, app3, app4);

        db.RoundResults.AddRange(
            new RoundResult { ApplicationId = app1.Id, CampaignRoundId = r1.Id, Decision = RoundDecision.PASS, IsPublished = true, DecidedByUserId = manager.Id, DecidedAtUtc = DateTime.UtcNow },
            new RoundResult { ApplicationId = app2.Id, CampaignRoundId = r1.Id, Decision = RoundDecision.PASS, IsPublished = true, DecidedByUserId = manager.Id, DecidedAtUtc = DateTime.UtcNow },
            new RoundResult { ApplicationId = app3.Id, CampaignRoundId = r1.Id, Decision = RoundDecision.FAIL, IsPublished = true, DecidedByUserId = manager.Id, DecidedAtUtc = DateTime.UtcNow },
            new RoundResult { ApplicationId = app1.Id, CampaignRoundId = r2.Id, Decision = RoundDecision.PASS, IsPublished = true, DecidedByUserId = manager.Id, DecidedAtUtc = DateTime.UtcNow },
            new RoundResult { ApplicationId = app2.Id, CampaignRoundId = r2.Id, Decision = RoundDecision.FAIL, IsPublished = true, DecidedByUserId = manager.Id, DecidedAtUtc = DateTime.UtcNow });

        db.InterviewInvitations.AddRange(
            new InterviewInvitation { ApplicationId = app1.Id, CampaignId = activeCampaign.Id, BookingDeadlineUtc = DateTime.UtcNow.AddDays(2), Status = InvitationStatus.ACTIVE, InvitedByUserId = manager.Id, InvitedAtUtc = DateTime.UtcNow },
            new InterviewInvitation { ApplicationId = app2.Id, CampaignId = activeCampaign.Id, BookingDeadlineUtc = DateTime.UtcNow.AddDays(2), Status = InvitationStatus.ACTIVE, InvitedByUserId = manager.Id, InvitedAtUtc = DateTime.UtcNow });

        db.InterviewBookings.AddRange(
            new InterviewBooking { ApplicationId = app1.Id, SlotId = slot.Id, Status = BookingStatus.ACTIVE, AttendanceStatus = AttendanceStatus.ATTENDED, BookedAtUtc = DateTime.UtcNow },
            new InterviewBooking { ApplicationId = app2.Id, SlotId = slot.Id, Status = BookingStatus.ACTIVE, AttendanceStatus = AttendanceStatus.ABSENT, BookedAtUtc = DateTime.UtcNow });

        await db.SaveChangesAsync();

        var service = new ResultService(db, new StubUserContext(manager.Id));

        // 1. Empty campaign -> Denominator == 0 MUST return "Chưa có dữ liệu"
        var emptyStats = await service.GetCampaignStatisticsAsync(emptyCampaign.Id);
        Assert.Equal(0, emptyStats.TotalApplications);
        Assert.Equal("Chưa có dữ liệu", emptyStats.Round1PassRate.DisplayValue);
        Assert.Equal("Chưa có dữ liệu", emptyStats.BookingRate.DisplayValue);
        Assert.Equal("Chưa có dữ liệu", emptyStats.OverallAcceptanceRate.DisplayValue);

        // 2. Populated campaign -> exact counts and rates
        var stats = await service.GetCampaignStatisticsAsync(activeCampaign.Id);
        Assert.Equal(4, stats.TotalApplications);
        Assert.Equal(2, stats.Round1Passed);
        Assert.Equal(1, stats.Round1Failed);
        Assert.Equal(1, stats.Round1Pending);
        Assert.Equal(2, stats.InvitedCount);
        Assert.Equal(2, stats.ActiveBookedCount);
        Assert.Equal(1, stats.AttendedCount);
        Assert.Equal(1, stats.AbsentCount);
        Assert.Equal(1, stats.Round2Passed);
        Assert.Equal(1, stats.Round2Failed);
        Assert.Equal(50m, stats.Round1PassRate.Percentage);
        Assert.Equal(25m, stats.OverallAcceptanceRate.Percentage);
    }
}
