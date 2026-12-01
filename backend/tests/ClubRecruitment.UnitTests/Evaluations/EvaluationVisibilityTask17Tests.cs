using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests.Evaluations;

public class EvaluationVisibilityTask17Tests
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
    public async Task ViewAndExportEvaluations_EnforcesStrictCommentVisibilityForRecruitersAndInterviewers()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var manager = new AppUser
        {
            Id = Guid.NewGuid(), Email = "mgr@fcode.edu.vn", NormalizedEmail = "MGR@FCODE.EDU.VN",
            UserName = "mgr@fcode.edu.vn", NormalizedUserName = "MGR@FCODE.EDU.VN", FullName = "Mgr", IsActive = true
        };
        var recruiterUngranted = new AppUser
        {
            Id = Guid.NewGuid(), Email = "rec1@fcode.edu.vn", NormalizedEmail = "REC1@FCODE.EDU.VN",
            UserName = "rec1@fcode.edu.vn", NormalizedUserName = "REC1@FCODE.EDU.VN", FullName = "Rec 1", IsActive = true
        };
        var recruiterGranted = new AppUser
        {
            Id = Guid.NewGuid(), Email = "rec2@fcode.edu.vn", NormalizedEmail = "REC2@FCODE.EDU.VN",
            UserName = "rec2@fcode.edu.vn", NormalizedUserName = "REC2@FCODE.EDU.VN", FullName = "Rec 2", IsActive = true
        };
        var interviewer1 = new AppUser
        {
            Id = Guid.NewGuid(), Email = "int1@fcode.edu.vn", NormalizedEmail = "INT1@FCODE.EDU.VN",
            UserName = "int1@fcode.edu.vn", NormalizedUserName = "INT1@FCODE.EDU.VN", FullName = "Int 1", IsActive = true
        };
        var interviewer2 = new AppUser
        {
            Id = Guid.NewGuid(), Email = "int2@fcode.edu.vn", NormalizedEmail = "INT2@FCODE.EDU.VN",
            UserName = "int2@fcode.edu.vn", NormalizedUserName = "INT2@FCODE.EDU.VN", FullName = "Int 2", IsActive = true
        };
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.NewGuid(), ClubId = club.Id, Title = "Fall 2026",
            OpenAtUtc = DateTime.UtcNow.AddDays(-5), CloseAtUtc = DateTime.UtcNow.AddDays(-1),
            Status = CampaignStatus.CLOSED, TermsVersion = "v1", CreatedByUserId = manager.Id
        };
        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(1), EndAtUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
            Mode = InterviewMode.ONLINE, LocationOrLink = "https://meet.google.com/vis",
            Capacity = 3, Status = InterviewSlotStatus.OPEN, CreatedByUserId = manager.Id
        };
        var app = new ApplicantEntity
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, FullName = "Candidate Y", StudentCode = "SE250001",
            NormalizedStudentCode = "SE250001", Major = "SE", Semester = "K20", Email = "y@fpt.edu.vn",
            NormalizedEmail = "Y@FPT.EDU.VN", PhoneNumber = "0900", FacebookUrl = "https://facebook.com/y",
            AcceptedTermsText = "Accepted", TermsVersion = "v1", AcceptedTermsAtUtc = DateTime.UtcNow, SubmittedAtUtc = DateTime.UtcNow
        };

        db.Clubs.Add(club);
        db.Users.AddRange(manager, recruiterUngranted, recruiterGranted, interviewer1, interviewer2);
        db.ClubUserPermissions.AddRange(
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = manager.Id, Email = manager.Email!, NormalizedEmail = manager.NormalizedEmail!,
                Role = ClubRole.CLUB_MANAGER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = recruiterUngranted.Id, Email = recruiterUngranted.Email!, NormalizedEmail = recruiterUngranted.NormalizedEmail!,
                Role = ClubRole.RECRUITER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = recruiterGranted.Id, Email = recruiterGranted.Email!, NormalizedEmail = recruiterGranted.NormalizedEmail!,
                Role = ClubRole.RECRUITER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = interviewer1.Id, Email = interviewer1.Email!, NormalizedEmail = interviewer1.NormalizedEmail!,
                Role = ClubRole.INTERVIEWER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = interviewer2.Id, Email = interviewer2.Email!, NormalizedEmail = interviewer2.NormalizedEmail!,
                Role = ClubRole.INTERVIEWER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = manager.Id, GrantedAtUtc = DateTime.UtcNow
            });
        db.RecruitmentCampaigns.Add(campaign);
        db.InterviewSlots.Add(slot);
        db.Applications.Add(app);
        db.InterviewBookings.Add(new InterviewBooking
        {
            ApplicationId = app.Id, SlotId = slot.Id, Status = BookingStatus.ACTIVE,
            AttendanceStatus = AttendanceStatus.ATTENDED, BookedAtUtc = DateTime.UtcNow
        });
        db.InterviewAssignments.AddRange(
            new InterviewAssignment
            {
                SlotId = slot.Id, InterviewerUserId = interviewer1.Id, AssignedByUserId = manager.Id,
                AssignedAtUtc = DateTime.UtcNow, IsActive = true
            },
            new InterviewAssignment
            {
                SlotId = slot.Id, InterviewerUserId = interviewer2.Id, AssignedByUserId = manager.Id,
                AssignedAtUtc = DateTime.UtcNow, IsActive = true
            });
        await db.SaveChangesAsync();

        var ctx = new MutableUserContext(manager.Id);
        var service = new EvaluationService(db, ctx);
        var criterion = await service.CreateCriterionAsync(
            campaign.Id,
            new CreateEvaluationCriterionRequest("Communication", null, 0m, 10m, 1m, 1));

        ctx.UserId = interviewer1.Id;
        var eval1 = await service.SaveEvaluationAsync(new UpsertEvaluationRequest(
            app.Id, "Secret comment 1", Submit: true, [new EvaluationScoreItemRequest(criterion.Id, 8m, "Detail 1")]));

        ctx.UserId = interviewer2.Id;
        await service.SaveEvaluationAsync(new UpsertEvaluationRequest(
            app.Id, "Secret comment 2", Submit: true, [new EvaluationScoreItemRequest(criterion.Id, 9m, "Detail 2")]));

        // Interviewer 1 only sees own sheet (1 sheet), NOT Interviewer 2's!
        ctx.UserId = interviewer1.Id;
        var int1Visible = await service.GetApplicationEvaluationsAsync(app.Id);
        Assert.Single(int1Visible);
        Assert.Equal("Secret comment 1", int1Visible[0].OverallComment);

        // Recruiter WITHOUT EvaluationViewPermission sees ZERO sheets in both read and CSV export!
        ctx.UserId = recruiterUngranted.Id;
        Assert.Empty(await service.GetApplicationEvaluationsAsync(app.Id));
        var ungrantedCsv = await service.ExportCampaignEvaluationsCsvAsync(campaign.Id);
        Assert.DoesNotContain("Secret comment", ungrantedCsv);

        // Manager grants EvaluationViewPermission for eval1 ONLY to recruiterGranted
        ctx.UserId = manager.Id;
        await service.GrantViewPermissionAsync(new GrantEvaluationViewPermissionRequest(
            campaign.Id, recruiterGranted.Id, SlotId: null, EvaluationId: eval1.Id));

        // Granted recruiter sees ONLY eval1 in both read and CSV export!
        ctx.UserId = recruiterGranted.Id;
        var recVisible = await service.GetApplicationEvaluationsAsync(app.Id);
        Assert.Single(recVisible);
        Assert.Equal(eval1.Id, recVisible[0].Id);

        var grantedCsv = await service.ExportCampaignEvaluationsCsvAsync(campaign.Id);
        Assert.Contains("Secret comment 1", grantedCsv);
        Assert.DoesNotContain("Secret comment 2", grantedCsv);
    }
}
