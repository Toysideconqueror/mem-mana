using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.DTOs.Results;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests;

public sealed class LaneCEvaluationsAndResultsTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _db = null!;
    private readonly FakeCurrentUser _currentUser = new();

    private Club _clubA = null!;
    private Club _clubB = null!;
    private User _admin = null!;
    private User _managerA = null!;
    private User _managerB = null!;
    private User _assignedInterviewer = null!;
    private User _unassignedInterviewer = null!;
    private User _applicant = null!;
    private User _otherApplicant = null!;
    private Campaign _campaign = null!;
    private InterviewSlot _round1Slot = null!;
    private InterviewSlot _round2Slot = null!;
    private ApplicationEntity _application = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();

        _clubA = new Club { Id = Guid.NewGuid(), Name = "Club A", Slug = "club-a" };
        _clubB = new Club { Id = Guid.NewGuid(), Name = "Club B", Slug = "club-b" };
        _admin = NewUser("admin@test.vn", UserRole.Admin, null);
        _managerA = NewUser("manager-a@test.vn", UserRole.ClubManager, _clubA.Id);
        _managerB = NewUser("manager-b@test.vn", UserRole.ClubManager, _clubB.Id);
        _assignedInterviewer = NewUser("interviewer-1@test.vn", UserRole.Interviewer, _clubA.Id);
        _unassignedInterviewer = NewUser("interviewer-2@test.vn", UserRole.Interviewer, _clubA.Id);
        _applicant = NewUser("applicant@test.vn", UserRole.Applicant, null);
        _otherApplicant = NewUser("other-applicant@test.vn", UserRole.Applicant, null);

        _campaign = new Campaign
        {
            Id = Guid.NewGuid(),
            ClubId = _clubA.Id,
            Title = "Tuyển thành viên K20",
            Status = CampaignStatus.Open,
            ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(7)
        };

        var start = DateTime.UtcNow.Date.AddDays(10).AddHours(2);
        _round1Slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = _campaign.Id, RoundNumber = 1,
            StartTimeUtc = start, EndTimeUtc = start.AddMinutes(30), Location = "P.101", Capacity = 2, BookedCount = 1
        };
        _round2Slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = _campaign.Id, RoundNumber = 2,
            StartTimeUtc = start.AddDays(3), EndTimeUtc = start.AddDays(3).AddMinutes(30), Location = "P.102", Capacity = 2
        };

        _application = new ApplicationEntity
        {
            Id = Guid.NewGuid(),
            CampaignId = _campaign.Id,
            ApplicantId = _applicant.Id,
            Motivation = "Muốn tham gia",
            Status = ApplicationStatus.Round1Booked
        };

        _db.Clubs.AddRange(_clubA, _clubB);
        _db.Users.AddRange(_admin, _managerA, _managerB, _assignedInterviewer, _unassignedInterviewer, _applicant, _otherApplicant);
        _db.Campaigns.Add(_campaign);
        _db.InterviewSlots.AddRange(_round1Slot, _round2Slot);
        _db.InterviewerAssignments.AddRange(
            new InterviewerAssignment { Id = Guid.NewGuid(), InterviewSlotId = _round1Slot.Id, InterviewerId = _assignedInterviewer.Id },
            new InterviewerAssignment { Id = Guid.NewGuid(), InterviewSlotId = _round2Slot.Id, InterviewerId = _assignedInterviewer.Id });
        _db.Applications.Add(_application);
        _db.Bookings.Add(new Booking
        {
            Id = Guid.NewGuid(), ApplicationId = _application.Id, InterviewSlotId = _round1Slot.Id, RoundNumber = 1
        });
        await _db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    // ---- Required by plan (Task 6, Step 1) ----

    [Fact]
    public async Task SubmitEvaluation_UnassignedInterviewer_ThrowsForbiddenException()
    {
        ActAs(_unassignedInterviewer);

        await Assert.ThrowsAsync<ForbiddenException>(() => EvaluationService().SubmitAsync(Round1Request()));
        Assert.Equal(0, await _db.Evaluations.CountAsync());
    }

    [Fact]
    public async Task GetEvaluationsForApplication_UnassignedInterviewer_ThrowsForbiddenException()
    {
        ActAs(_assignedInterviewer);
        await EvaluationService().SubmitAsync(Round1Request());

        ActAs(_unassignedInterviewer);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => EvaluationService().ListByApplicationAsync(_application.Id, 1));
    }

    [Fact]
    public async Task GetPublicResult_NeverExposesInternalNotesProperty()
    {
        ActAs(_assignedInterviewer);
        await EvaluationService().SubmitAsync(Round1Request(notes: "Secret R1 note"));

        var dtoProperties = typeof(ApplicantResultDto).GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain(nameof(EvaluationPrivateDto.InternalNotes), dtoProperties);
        Assert.DoesNotContain(dtoProperties, name => name.Contains("Score", StringComparison.OrdinalIgnoreCase));

        ActAs(_applicant);
        var result = await ResultService().GetApplicantPublicResultAsync(_application.Id);

        var serialized = System.Text.Json.JsonSerializer.Serialize(result);
        Assert.DoesNotContain("Secret R1 note", serialized);
        Assert.Equal(_application.Id, result.ApplicationId);
    }

    [Fact]
    public async Task DecideRound1_ClubManagerOtherClub_ThrowsForbiddenException()
    {
        ActAs(_managerB);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => ResultService().DecideRound1Async(_application.Id, new Round1DecisionRequest(true)));

        var stored = await _db.Applications.AsNoTracking().SingleAsync(a => a.Id == _application.Id);
        Assert.Equal(ApplicationStatus.Round1Booked, stored.Status);
    }

    [Fact]
    public async Task DecideRound1AndFinal_ValidTransitions_UpdateStatusAndFunnelCountsAccurately()
    {
        // A second application that fails round 1, and a third rejected at screening.
        var failing = await AddApplicationAsync(_otherApplicant, ApplicationStatus.Round1Booked, bookRound1: true);
        var screenedOut = await AddApplicationAsync(NewUserSaved("screened@test.vn"), ApplicationStatus.Rejected, bookRound1: false);
        Assert.NotNull(screenedOut);

        ActAs(_managerA);
        var results = ResultService();

        var afterRound1 = await results.DecideRound1Async(_application.Id, new Round1DecisionRequest(true));
        Assert.Equal(ApplicationStatus.Round1Passed, afterRound1.Status);
        Assert.Equal(ApplicationStatus.Round1Failed,
            (await results.DecideRound1Async(failing.Id, new Round1DecisionRequest(false))).Status);

        // Applicant books round 2 (Lane B behaviour, simulated here).
        await BookRound2Async(_application);

        var final = await results.DecideFinalAsync(_application.Id, new FinalDecisionRequest(true));
        Assert.Equal(ApplicationStatus.Accepted, final.Status);

        var funnel = await results.GetCampaignFunnelAsync(_campaign.Id);
        Assert.Equal(_campaign.Id, funnel.CampaignId);
        Assert.Equal(3, funnel.TotalSubmitted);
        Assert.Equal(2, funnel.ApprovedForRound1);
        Assert.Equal(2, funnel.Round1Booked);
        Assert.Equal(1, funnel.Round1Passed);
        Assert.Equal(1, funnel.Round1Failed);
        Assert.Equal(1, funnel.Round2Booked);
        Assert.Equal(1, funnel.Accepted);
        Assert.Equal(1, funnel.Rejected);

        ActAs(_applicant);
        var publicResult = await results.GetApplicantPublicResultAsync(_application.Id);
        Assert.Equal(ApplicationStatus.Accepted, publicResult.Status);
        Assert.Equal("Passed", publicResult.Round1Outcome);
        Assert.Equal("Passed", publicResult.Round2Outcome);
        Assert.Equal("Accepted", publicResult.FinalDecision);
    }

    // ---- Additional guards ----

    [Fact]
    public async Task SubmitEvaluation_AssignedInterviewer_ComputesTotalAndUpsertsSameRound()
    {
        ActAs(_assignedInterviewer);
        var service = EvaluationService();

        var first = await service.SubmitAsync(Round1Request(communication: 8, technical: 7, culture: 9));
        Assert.Equal(1, first.RoundNumber);
        Assert.Equal(8m, first.TotalScore);
        Assert.Equal(_assignedInterviewer.FullName, first.InterviewerName);

        var second = await service.SubmitAsync(Round1Request(communication: 10, technical: 9, culture: 9, notes: "Updated"));
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(9.33m, second.TotalScore);
        Assert.Equal("Updated", second.InternalNotes);
        Assert.Equal(1, await _db.Evaluations.CountAsync());
    }

    [Theory]
    [InlineData(-1, 5, 5)]
    [InlineData(5, 10.5, 5)]
    [InlineData(5, 5, 11)]
    public async Task SubmitEvaluation_ScoreOutOfRange_ThrowsBadRequestException(double communication, double technical, double culture)
    {
        ActAs(_assignedInterviewer);

        await Assert.ThrowsAsync<BadRequestException>(() => EvaluationService().SubmitAsync(
            Round1Request((decimal)communication, (decimal)technical, (decimal)culture)));
    }

    [Fact]
    public async Task SubmitEvaluation_ApplicationWithoutActiveBookingInSlot_ThrowsForbiddenException()
    {
        ActAs(_assignedInterviewer);

        // Assigned to the round 2 slot, but the application has no booking there.
        var request = Round1Request() with { InterviewSlotId = _round2Slot.Id };
        await Assert.ThrowsAsync<ForbiddenException>(() => EvaluationService().SubmitAsync(request));
    }

    [Fact]
    public async Task ListByApplication_ClubManagerOtherClub_ThrowsForbiddenException()
    {
        ActAs(_managerB);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => EvaluationService().ListByApplicationAsync(_application.Id, null));
    }

    [Fact]
    public async Task ListByApplication_Applicant_ThrowsForbiddenException()
    {
        ActAs(_applicant);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => EvaluationService().ListByApplicationAsync(_application.Id, null));
    }

    [Fact]
    public async Task ListByCampaign_ClubManager_ReturnsAverageScorePerApplication()
    {
        ActAs(_assignedInterviewer);
        await EvaluationService().SubmitAsync(Round1Request(communication: 6, technical: 6, culture: 6));

        ActAs(_managerA);
        var rows = await EvaluationService().ListByCampaignAsync(_campaign.Id, 1);

        var row = Assert.Single(rows);
        Assert.Equal(_application.Id, row.ApplicationId);
        Assert.Equal(_applicant.FullName, row.ApplicantName);
        Assert.Equal(1, row.EvaluationCount);
        Assert.Equal(6m, row.AverageTotalScore);
    }

    [Fact]
    public async Task DecideRound1_WrongStatus_ThrowsConflictException()
    {
        ActAs(_managerA);
        var results = ResultService();
        await results.DecideRound1Async(_application.Id, new Round1DecisionRequest(true));

        await Assert.ThrowsAsync<ConflictException>(
            () => results.DecideRound1Async(_application.Id, new Round1DecisionRequest(false)));
        await Assert.ThrowsAsync<ConflictException>(
            () => results.DecideFinalAsync(_application.Id, new FinalDecisionRequest(true)));
    }

    [Fact]
    public async Task GetPublicResult_AnotherApplicantsApplication_ThrowsForbiddenException()
    {
        ActAs(_otherApplicant);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => ResultService().GetApplicantPublicResultAsync(_application.Id));
    }

    // ---- PR #4 review: cross-round and cancelled-booking privacy ----

    [Fact]
    public async Task ListByApplication_InterviewerAssignedOnlyToRound1_NoRoundFilter_ReturnsOnlyRound1Evaluations()
    {
        var round1Only = await AddInterviewerAsync("round1-only@test.vn", _round1Slot);

        ActAs(round1Only);
        await EvaluationService().SubmitAsync(Round1Request(notes: "R1 note"));

        await BookRound2Async(_application);
        ActAs(_assignedInterviewer);
        await EvaluationService().SubmitAsync(Round1Request(notes: "Secret R2 note") with { InterviewSlotId = _round2Slot.Id });

        ActAs(round1Only);
        var visible = await EvaluationService().ListByApplicationAsync(_application.Id, null);

        Assert.NotEmpty(visible);
        Assert.All(visible, e => Assert.Equal(1, e.RoundNumber));
        Assert.DoesNotContain(visible, e => e.InternalNotes == "Secret R2 note");
        await Assert.ThrowsAsync<ForbiddenException>(
            () => EvaluationService().ListByApplicationAsync(_application.Id, 2));
    }

    [Fact]
    public async Task ListByApplication_InterviewerOfCancelledBookingSlot_ThrowsForbiddenException()
    {
        // Applicant reschedules from _round1Slot (interviewer X = _assignedInterviewer) to another round 1 slot (interviewer Y).
        var otherRound1Slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = _campaign.Id, RoundNumber = 1,
            StartTimeUtc = _round1Slot.StartTimeUtc.AddHours(1), EndTimeUtc = _round1Slot.EndTimeUtc.AddHours(1),
            Location = "P.103", Capacity = 1
        };
        _db.InterviewSlots.Add(otherRound1Slot);
        await _db.SaveChangesAsync();
        var interviewerY = await AddInterviewerAsync("interviewer-y@test.vn", otherRound1Slot);

        var oldBooking = await _db.Bookings.SingleAsync(b => b.ApplicationId == _application.Id && b.InterviewSlotId == _round1Slot.Id);
        oldBooking.Status = BookingStatus.Cancelled;
        await _db.SaveChangesAsync();
        _db.Bookings.Add(new Booking
        {
            Id = Guid.NewGuid(), ApplicationId = _application.Id, InterviewSlotId = otherRound1Slot.Id, RoundNumber = 1
        });
        await _db.SaveChangesAsync();

        ActAs(interviewerY);
        await EvaluationService().SubmitAsync(Round1Request(notes: "Y private note") with { InterviewSlotId = otherRound1Slot.Id });

        ActAs(_assignedInterviewer);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => EvaluationService().ListByApplicationAsync(_application.Id, null));
        await Assert.ThrowsAsync<ForbiddenException>(
            () => EvaluationService().ListByApplicationAsync(_application.Id, 1));
    }

    [Fact]
    public async Task SubmitEvaluation_UnassignedInterviewerUnknownApplication_ThrowsForbiddenNotNotFound()
    {
        ActAs(_unassignedInterviewer);

        var request = Round1Request() with { ApplicationId = Guid.NewGuid() };
        await Assert.ThrowsAsync<ForbiddenException>(() => EvaluationService().SubmitAsync(request));
    }

    [Fact]
    public async Task SubmitEvaluation_InternalNotesTooLong_ThrowsBadRequestException()
    {
        ActAs(_assignedInterviewer);

        await Assert.ThrowsAsync<BadRequestException>(
            () => EvaluationService().SubmitAsync(Round1Request(notes: new string('x', 4001))));
        Assert.Equal(0, await _db.Evaluations.CountAsync());
    }

    // ---- Helpers ----

    private async Task<User> AddInterviewerAsync(string email, InterviewSlot slot)
    {
        var interviewer = NewUser(email, UserRole.Interviewer, _clubA.Id);
        _db.Users.Add(interviewer);
        _db.InterviewerAssignments.Add(new InterviewerAssignment
        {
            Id = Guid.NewGuid(), InterviewSlotId = slot.Id, InterviewerId = interviewer.Id
        });
        await _db.SaveChangesAsync();
        return interviewer;
    }

    private EvaluationService EvaluationService() => new(_db, _currentUser);

    private ResultService ResultService() => new(_db, _currentUser);

    private SubmitEvaluationRequest Round1Request(
        decimal communication = 8, decimal technical = 7, decimal culture = 9, string notes = "Ổn") =>
        new(_application.Id, _round1Slot.Id, communication, technical, culture, EvaluationRecommendation.Pass, notes);

    private void ActAs(User user)
    {
        _currentUser.UserId = user.Id;
        _currentUser.Role = user.Role;
        _currentUser.ClubId = user.ClubId;
        _db.ChangeTracker.Clear();
    }

    private static User NewUser(string email, UserRole role, Guid? clubId) => new()
    {
        Id = Guid.NewGuid(),
        Email = email,
        FullName = email.Split('@')[0],
        PasswordHash = "hashed",
        Role = role,
        ClubId = clubId
    };

    private User NewUserSaved(string email)
    {
        var user = NewUser(email, UserRole.Applicant, null);
        _db.Users.Add(user);
        return user;
    }

    private async Task<ApplicationEntity> AddApplicationAsync(User applicant, ApplicationStatus status, bool bookRound1)
    {
        var application = new ApplicationEntity
        {
            Id = Guid.NewGuid(), CampaignId = _campaign.Id, ApplicantId = applicant.Id,
            Motivation = "Test", Status = status
        };
        _db.Applications.Add(application);
        if (bookRound1)
        {
            _db.Bookings.Add(new Booking
            {
                Id = Guid.NewGuid(), ApplicationId = application.Id, InterviewSlotId = _round1Slot.Id, RoundNumber = 1
            });
        }

        await _db.SaveChangesAsync();
        return application;
    }

    private async Task BookRound2Async(ApplicationEntity application)
    {
        var stored = await _db.Applications.SingleAsync(a => a.Id == application.Id);
        stored.Status = ApplicationStatus.Round2Booked;
        _db.Bookings.Add(new Booking
        {
            Id = Guid.NewGuid(), ApplicationId = application.Id, InterviewSlotId = _round2Slot.Id, RoundNumber = 2
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; }
        public UserRole Role { get; set; }
        public Guid? ClubId { get; set; }
        public bool IsAuthenticated => UserId != Guid.Empty;
    }
}
