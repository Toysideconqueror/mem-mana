using ClubRecruitment.Application.Common.Exceptions;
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

public class EvaluationTask16Tests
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
    public async Task UpsertEvaluation_EnforcesAssignment_ScoreRange_DraftSubmit_AndOwnership()
    {
        await using var db = CreateDbContext();
        var club = new Club { Id = Guid.NewGuid(), Name = "F-Code", Slug = "f-code", IsActive = true };
        var recruiter = new AppUser
        {
            Id = Guid.NewGuid(), Email = "rec@fcode.edu.vn", NormalizedEmail = "REC@FCODE.EDU.VN",
            UserName = "rec@fcode.edu.vn", NormalizedUserName = "REC@FCODE.EDU.VN", FullName = "Rec", IsActive = true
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
            Status = CampaignStatus.CLOSED, TermsVersion = "v1", CreatedByUserId = recruiter.Id
        };
        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id,
            StartAtUtc = DateTime.UtcNow.AddDays(1), EndAtUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
            Mode = InterviewMode.ONLINE, LocationOrLink = "https://meet.google.com/eval",
            Capacity = 3, Status = InterviewSlotStatus.OPEN, CreatedByUserId = recruiter.Id
        };
        var app = new ApplicantEntity
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, FullName = "Candidate X", StudentCode = "SE240001",
            NormalizedStudentCode = "SE240001", Major = "SE", Semester = "K20", Email = "x@fpt.edu.vn",
            NormalizedEmail = "X@FPT.EDU.VN", PhoneNumber = "0900", FacebookUrl = "https://facebook.com/x",
            AcceptedTermsText = "Accepted", TermsVersion = "v1", AcceptedTermsAtUtc = DateTime.UtcNow, SubmittedAtUtc = DateTime.UtcNow
        };

        db.Clubs.Add(club);
        db.Users.AddRange(recruiter, interviewer1, interviewer2);
        db.ClubUserPermissions.AddRange(
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = recruiter.Id, Email = recruiter.Email!, NormalizedEmail = recruiter.NormalizedEmail!,
                Role = ClubRole.RECRUITER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = recruiter.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = interviewer1.Id, Email = interviewer1.Email!, NormalizedEmail = interviewer1.NormalizedEmail!,
                Role = ClubRole.INTERVIEWER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = recruiter.Id, GrantedAtUtc = DateTime.UtcNow
            },
            new ClubUserPermission
            {
                ClubId = club.Id, UserId = interviewer2.Id, Email = interviewer2.Email!, NormalizedEmail = interviewer2.NormalizedEmail!,
                Role = ClubRole.INTERVIEWER, Status = ClubPermissionStatus.ACTIVE, GrantedByUserId = recruiter.Id, GrantedAtUtc = DateTime.UtcNow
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
                SlotId = slot.Id, InterviewerUserId = interviewer1.Id, AssignedByUserId = recruiter.Id,
                AssignedAtUtc = DateTime.UtcNow, IsActive = true
            },
            new InterviewAssignment
            {
                SlotId = slot.Id, InterviewerUserId = interviewer2.Id, AssignedByUserId = recruiter.Id,
                AssignedAtUtc = DateTime.UtcNow, IsActive = true
            });
        await db.SaveChangesAsync();

        var ctx = new MutableUserContext(recruiter.Id);
        var service = new EvaluationService(db, ctx);

        // Recruiter configures criterion [0..10]
        var criterion = await service.CreateCriterionAsync(
            campaign.Id,
            new CreateEvaluationCriterionRequest("Problem Solving", "Algorithmic thinking", 0m, 10m, 2m, 1));

        // Switch to interviewer1
        ctx.UserId = interviewer1.Id;

        // Out-of-bounds score (12 > 10) rejected!
        var rangeEx = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.SaveEvaluationAsync(new UpsertEvaluationRequest(
                app.Id,
                "Too high",
                Submit: false,
                [new EvaluationScoreItemRequest(criterion.Id, 12m, "Exceeded max")])));
        Assert.Equal("SCORE_OUT_OF_RANGE", rangeEx.ErrorCode);

        // Save valid DRAFT
        var draft = await service.SaveEvaluationAsync(new UpsertEvaluationRequest(
            app.Id,
            "Solid performance",
            Submit: false,
            [new EvaluationScoreItemRequest(criterion.Id, 8.5m, "Good approach")]));
        Assert.Equal(EvaluationStatus.DRAFT, draft.Status);

        // Interviewer 2 tries to edit Interviewer 1's sheet -> rejected!
        ctx.UserId = interviewer2.Id;
        var ownerEx = await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.UpdateEvaluationByIdAsync(draft.Id, new UpdateEvaluationRequest(
                "Tampered",
                Submit: true,
                [new EvaluationScoreItemRequest(criterion.Id, 1m, "Tamper")])));
        Assert.Equal("CANNOT_EDIT_OTHER_EVALUATION", ownerEx.ErrorCode);

        // Interviewer 1 submits sheet -> Status = SUBMITTED
        ctx.UserId = interviewer1.Id;
        var submitted = await service.UpdateEvaluationByIdAsync(draft.Id, new UpdateEvaluationRequest(
            "Final comment",
            Submit: true,
            [new EvaluationScoreItemRequest(criterion.Id, 9m, "Great")]));
        Assert.Equal(EvaluationStatus.SUBMITTED, submitted.Status);
        Assert.Equal(18m, submitted.TotalWeightedScore);
    }
}
