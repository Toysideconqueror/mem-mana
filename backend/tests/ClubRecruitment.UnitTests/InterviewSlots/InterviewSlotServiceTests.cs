using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.InterviewSlots;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.InterviewSlots;

public class InterviewSlotServiceTests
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
    public async Task CreateAndCancelSlot_ValidatesTimeAndCapacity_AndSoftCancels()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var recruiter = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "rec@fcode.edu.vn",
            NormalizedEmail = "REC@FCODE.EDU.VN",
            UserName = "rec@fcode.edu.vn",
            NormalizedUserName = "REC@FCODE.EDU.VN",
            FullName = "Rec",
            IsActive = true
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(),
            ClubId = club.Id,
            Title = "Fall 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-5),
            CloseAtUtc = DateTime.UtcNow.AddDays(5),
            Status = CampaignStatus.PUBLISHED,
            TermsVersion = "v1",
            CreatedByUserId = recruiter.Id
        };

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
        await db.SaveChangesAsync();

        var service = new InterviewSlotService(db, new StubUserContext(recruiter.Id));
        var start = DateTime.UtcNow.AddDays(2);

        // Invalid time range
        var badWindow = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateSlotAsync(new CreateInterviewSlotRequest(
                campaign.Id, start.AddHours(2), start, InterviewMode.OFFLINE, "Room 201", 5)));
        Assert.Equal("INVALID_SLOT_WINDOW", badWindow.ErrorCode);

        // Invalid capacity <= 0
        var badCap = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.CreateSlotAsync(new CreateInterviewSlotRequest(
                campaign.Id, start, start.AddHours(1), InterviewMode.ONLINE, "https://meet.google.com/abc", 0)));
        Assert.Equal("INVALID_SLOT_CAPACITY", badCap.ErrorCode);

        // Valid creation
        var slot = await service.CreateSlotAsync(new CreateInterviewSlotRequest(
            campaign.Id, start, start.AddHours(1), InterviewMode.ONLINE, "https://meet.google.com/abc", 4));
        Assert.Equal(InterviewSlotStatus.OPEN, slot.Status);
        Assert.Equal(4, slot.Capacity);

        // Soft cancel does NOT delete record from database
        var cancelled = await service.CancelSlotAsync(slot.Id);
        Assert.Equal(InterviewSlotStatus.CANCELLED, cancelled.Status);
        Assert.NotNull(cancelled.CancelledAtUtc);
        Assert.Equal(1, await db.InterviewSlots.CountAsync());
    }
}
