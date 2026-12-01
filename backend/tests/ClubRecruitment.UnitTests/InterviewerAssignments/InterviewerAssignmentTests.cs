using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.InterviewerAssignments;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests.InterviewerAssignments;

public class InterviewerAssignmentTests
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
    public async Task AssignInterviewer_EnforcesInterviewerRole_BlocksTimeOverlap_ReturnsMySchedule_AndRestrictsApplicationAccess()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var manager = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "mgr@fcode.edu.vn",
            NormalizedEmail = "MGR@FCODE.EDU.VN",
            UserName = "mgr@fcode.edu.vn",
            NormalizedUserName = "MGR@FCODE.EDU.VN",
            FullName = "Manager",
            IsActive = true
        };
        var interviewer = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "interviewer@fcode.edu.vn",
            NormalizedEmail = "INTERVIEWER@FCODE.EDU.VN",
            UserName = "interviewer@fcode.edu.vn",
            NormalizedUserName = "INTERVIEWER@FCODE.EDU.VN",
            FullName = "Interviewer 1",
            IsActive = true
        };
        var recruiterOnly = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "rec@fcode.edu.vn",
            NormalizedEmail = "REC@FCODE.EDU.VN",
            UserName = "rec@fcode.edu.vn",
            NormalizedUserName = "REC@FCODE.EDU.VN",
            FullName = "Recruiter Only",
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
            CreatedByUserId = manager.Id
        };

        var baseTime = DateTime.UtcNow.AddDays(3);
        var slot1 = new InterviewSlot
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            StartAtUtc = baseTime,
            EndAtUtc = baseTime.AddHours(1),
            Mode = InterviewMode.ONLINE,
            LocationOrLink = "https://meet.google.com/slot-1",
            Capacity = 3,
            Status = InterviewSlotStatus.OPEN,
            CreatedByUserId = manager.Id
        };
        var overlappingSlot = new InterviewSlot
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            StartAtUtc = baseTime.AddMinutes(30),
            EndAtUtc = baseTime.AddMinutes(90),
            Mode = InterviewMode.ONLINE,
            LocationOrLink = "https://meet.google.com/slot-2",
            Capacity = 3,
            Status = InterviewSlotStatus.OPEN,
            CreatedByUserId = manager.Id
        };

        var assignedApp = new ApplicantEntity
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            FullName = "Assigned Applicant",
            StudentCode = "SE210001",
            NormalizedStudentCode = "SE210001",
            Major = "SE",
            Semester = "K21",
            Email = "a1@fpt.edu.vn",
            NormalizedEmail = "A1@FPT.EDU.VN",
            PhoneNumber = "0901",
            FacebookUrl = "https://facebook.com/a1",
            AcceptedTermsText = "Accepted",
            TermsVersion = "v1",
            AcceptedTermsAtUtc = DateTime.UtcNow,
            SubmittedAtUtc = DateTime.UtcNow
        };
        var unassignedApp = new ApplicantEntity
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            FullName = "Unassigned Applicant",
            StudentCode = "SE210002",
            NormalizedStudentCode = "SE210002",
            Major = "SE",
            Semester = "K21",
            Email = "a2@fpt.edu.vn",
            NormalizedEmail = "A2@FPT.EDU.VN",
            PhoneNumber = "0902",
            FacebookUrl = "https://facebook.com/a2",
            AcceptedTermsText = "Accepted",
            TermsVersion = "v1",
            AcceptedTermsAtUtc = DateTime.UtcNow,
            SubmittedAtUtc = DateTime.UtcNow
        };

        db.Clubs.Add(club);
        db.Users.AddRange(manager, interviewer, recruiterOnly);
        db.ClubUserPermissions.AddRange(
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = manager.Id, Email = manager.Email!, NormalizedEmail = manager.NormalizedEmail!,
                Role = ClubRole.CLUB_MANAGER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = interviewer.Id, Email = interviewer.Email!, NormalizedEmail = interviewer.NormalizedEmail!,
                Role = ClubRole.INTERVIEWER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = recruiterOnly.Id, Email = recruiterOnly.Email!, NormalizedEmail = recruiterOnly.NormalizedEmail!,
                Role = ClubRole.RECRUITER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            });
        db.RecruitmentCampaigns.Add(campaign);
        db.InterviewSlots.AddRange(slot1, overlappingSlot);
        db.Applications.AddRange(assignedApp, unassignedApp);
        await db.SaveChangesAsync();

        var ctx = new MutableUserContext(manager.Id);
        var service = new InterviewerAssignmentService(db, ctx);

        // 1. Reject user without INTERVIEWER role
        var notInterviewerEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.AssignInterviewerAsync(new CreateInterviewerAssignmentRequest(slot1.Id, recruiterOnly.Id, null)));
        Assert.Equal("TARGET_NOT_INTERVIEWER", notInterviewerEx.ErrorCode);

        // 2. Valid assignment to slot1 + assignedApp
        var a1 = await service.AssignInterviewerAsync(new CreateInterviewerAssignmentRequest(slot1.Id, interviewer.Id, assignedApp.Id));
        Assert.Equal(interviewer.Id, a1.InterviewerUserId);

        // 3. Reject overlapping slot assignment for same interviewer
        var overlapEx = await Assert.ThrowsAsync<ConflictException>(() =>
            service.AssignInterviewerAsync(new CreateInterviewerAssignmentRequest(overlappingSlot.Id, interviewer.Id, null)));
        Assert.Equal("INTERVIEWER_SCHEDULE_CONFLICT", overlapEx.ErrorCode);

        // 4. Switch to interviewer -> "My schedule" returns slot1, can read assignedApp, CANNOT read unassignedApp!
        ctx.UserId = interviewer.Id;
        var mySchedule = await service.GetMyScheduleAsync();
        Assert.Single(mySchedule);
        Assert.Equal(slot1.Id, mySchedule[0].SlotId);

        var appService = new ApplicationService(db, ctx);
        var viewed = await appService.GetManagedApplicationByIdAsync(assignedApp.Id);
        Assert.Equal("Assigned Applicant", viewed.FullName);

        var deniedEx = await Assert.ThrowsAsync<ForbiddenException>(() =>
            appService.GetManagedApplicationByIdAsync(unassignedApp.Id));
        Assert.Equal("APPLICATION_NOT_ASSIGNED", deniedEx.ErrorCode);
    }
}
