using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.DTOs.InterviewerAssignments;
using ClubRecruitment.Application.DTOs.InterviewSlots;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.UnitTests;

public sealed class LaneBApplicationsAndSlotsTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _db = null!;
    private readonly FakeCurrentUser _currentUser = new();

    private Club _clubA = null!;
    private Club _clubB = null!;
    private User _admin = null!;
    private User _managerA = null!;
    private User _managerB = null!;
    private User _interviewer = null!;
    private User _otherInterviewer = null!;
    private User _interviewerClubB = null!;
    private User _applicant = null!;
    private User _otherApplicant = null!;
    private Campaign _campaign = null!;
    private Campaign _draftCampaign = null!;
    private Campaign _expiredCampaign = null!;
    private DateTime _day;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();

        _day = DateTime.SpecifyKind(DateTime.UtcNow.Date.AddDays(10), DateTimeKind.Utc);

        _clubA = new Club { Id = Guid.NewGuid(), Name = "Club A", Slug = "club-a" };
        _clubB = new Club { Id = Guid.NewGuid(), Name = "Club B", Slug = "club-b" };
        _admin = NewUser("admin@test.vn", UserRole.Admin, null);
        _managerA = NewUser("manager-a@test.vn", UserRole.ClubManager, _clubA.Id);
        _managerB = NewUser("manager-b@test.vn", UserRole.ClubManager, _clubB.Id);
        _interviewer = NewUser("interviewer-1@test.vn", UserRole.Interviewer, _clubA.Id);
        _otherInterviewer = NewUser("interviewer-2@test.vn", UserRole.Interviewer, _clubA.Id);
        _interviewerClubB = NewUser("interviewer-b@test.vn", UserRole.Interviewer, _clubB.Id);
        _applicant = NewUser("applicant@test.vn", UserRole.Applicant, null);
        _otherApplicant = NewUser("other-applicant@test.vn", UserRole.Applicant, null);

        _campaign = NewCampaign("Tuyển K20", CampaignStatus.Open, DateTime.UtcNow.AddDays(7));
        _draftCampaign = NewCampaign("Bản nháp", CampaignStatus.Draft, DateTime.UtcNow.AddDays(7));
        _expiredCampaign = NewCampaign("Hết hạn", CampaignStatus.Open, DateTime.UtcNow.AddDays(-1));

        _db.Clubs.AddRange(_clubA, _clubB);
        _db.Users.AddRange(_admin, _managerA, _managerB, _interviewer, _otherInterviewer, _interviewerClubB, _applicant, _otherApplicant);
        _db.Campaigns.AddRange(_campaign, _draftCampaign, _expiredCampaign);
        await _db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    // ---- Required by plan (Task 4, Step 1) ----

    [Fact]
    public async Task Apply_DuplicateApplicationForSameCampaign_ThrowsConflictException()
    {
        ActAs(_applicant);
        await ApplicationService().CreateAsync(ApplyRequest(_campaign.Id));

        ActAs(_applicant);
        await Assert.ThrowsAsync<ConflictException>(() => ApplicationService().CreateAsync(ApplyRequest(_campaign.Id)));
        Assert.Equal(1, await _db.Applications.CountAsync());
    }

    [Fact]
    public async Task CreateSlot_ClubManagerFromOtherClub_ThrowsForbiddenException()
    {
        ActAs(_managerB);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => SlotService().CreateAsync(_campaign.Id, SlotRequest(1, At(10), At(11))));
        Assert.Equal(0, await _db.InterviewSlots.CountAsync());
    }

    [Fact]
    public async Task AssignInterviewer_OverlappingSlotTime_ThrowsConflictException()
    {
        var slotA = await AddSlotAsync(1, At(10), At(11));
        var slotB = await AddSlotAsync(1, At(10, 30), At(11, 30));
        var slotC = await AddSlotAsync(1, At(11), At(12));

        ActAs(_managerA);
        await AssignmentService().AssignAsync(slotA.Id, new AssignInterviewerRequest(_interviewer.Id));

        ActAs(_managerA);
        await Assert.ThrowsAsync<ConflictException>(
            () => AssignmentService().AssignAsync(slotB.Id, new AssignInterviewerRequest(_interviewer.Id)));

        // Adjacent slot (11:00-12:00 right after 10:00-11:00) does not overlap.
        ActAs(_managerA);
        var adjacent = await AssignmentService().AssignAsync(slotC.Id, new AssignInterviewerRequest(_interviewer.Id));

        Assert.Equal(slotC.Id, adjacent.InterviewSlotId);
        Assert.Equal(2, await _db.InterviewerAssignments.CountAsync(a => a.InterviewerId == _interviewer.Id));
    }

    [Fact]
    public async Task ApproveForRound1_TransitionsSubmittedToApprovedForRound1()
    {
        var application = await AddApplicationAsync(_applicant, ApplicationStatus.Submitted);

        ActAs(_managerA);
        var dto = await ApplicationService().SetRound1EligibilityAsync(application.Id, new Round1EligibilityRequest(true));

        Assert.Equal(ApplicationStatus.ApprovedForRound1, dto.Status);
        Assert.Equal(ApplicationStatus.ApprovedForRound1, (await _db.Applications.SingleAsync()).Status);
    }

    // ---- Applications ----

    [Fact]
    public async Task Apply_OpenCampaignBeforeDeadline_CreatesSubmittedApplication()
    {
        _applicant.StudentCode = "SE123456";
        await _db.SaveChangesAsync();

        ActAs(_applicant);
        var dto = await ApplicationService().CreateAsync(
            new CreateApplicationRequest(_campaign.Id, "  Muốn tham gia CLB  ", " https://portfolio.test "));

        Assert.Equal(ApplicationStatus.Submitted, dto.Status);
        Assert.Equal(_applicant.Id, dto.ApplicantId);
        Assert.Equal("Muốn tham gia CLB", dto.Motivation);
        Assert.Equal("https://portfolio.test", dto.PortfolioUrl);
        Assert.Equal(_clubA.Id, dto.ClubId);
        Assert.Equal("Club A", dto.ClubName);
        Assert.Equal("SE123456", dto.StudentCode);
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("expired")]
    public async Task Apply_CampaignNotOpenOrPastDeadline_ThrowsConflictException(string which)
    {
        var campaignId = which == "draft" ? _draftCampaign.Id : _expiredCampaign.Id;

        ActAs(_applicant);
        await Assert.ThrowsAsync<ConflictException>(() => ApplicationService().CreateAsync(ApplyRequest(campaignId)));
    }

    [Fact]
    public async Task Apply_EmptyMotivation_ThrowsBadRequestException()
    {
        ActAs(_applicant);
        await Assert.ThrowsAsync<BadRequestException>(
            () => ApplicationService().CreateAsync(new CreateApplicationRequest(_campaign.Id, "   ", null)));
    }

    [Fact]
    public async Task Apply_NonApplicantRole_ThrowsForbiddenException()
    {
        ActAs(_managerA);
        await Assert.ThrowsAsync<ForbiddenException>(() => ApplicationService().CreateAsync(ApplyRequest(_campaign.Id)));
    }

    [Fact]
    public async Task Apply_UnknownCampaign_ThrowsNotFoundException()
    {
        ActAs(_applicant);
        await Assert.ThrowsAsync<NotFoundException>(() => ApplicationService().CreateAsync(ApplyRequest(Guid.NewGuid())));
    }

    [Fact]
    public async Task ListMine_ReturnsOnlyCurrentApplicantsApplications()
    {
        await AddApplicationAsync(_applicant, ApplicationStatus.Submitted);
        await AddApplicationAsync(_otherApplicant, ApplicationStatus.Submitted);

        ActAs(_applicant);
        var mine = await ApplicationService().ListMineAsync();

        Assert.Single(mine);
        Assert.Equal(_applicant.Id, mine[0].ApplicantId);
    }

    [Fact]
    public async Task GetById_OtherApplicant_ThrowsForbiddenException()
    {
        var application = await AddApplicationAsync(_applicant, ApplicationStatus.Submitted);

        ActAs(_otherApplicant);
        await Assert.ThrowsAsync<ForbiddenException>(() => ApplicationService().GetByIdAsync(application.Id));
    }

    [Fact]
    public async Task GetById_ClubManagerOtherClub_ThrowsForbiddenException()
    {
        var application = await AddApplicationAsync(_applicant, ApplicationStatus.Submitted);

        ActAs(_managerB);
        await Assert.ThrowsAsync<ForbiddenException>(() => ApplicationService().GetByIdAsync(application.Id));

        ActAs(_managerA);
        var dto = await ApplicationService().GetByIdAsync(application.Id);
        Assert.Equal(application.Id, dto.Id);
    }

    [Fact]
    public async Task GetById_Interviewer_OnlyWhenAssignedToSlotWithActiveBooking()
    {
        var application = await AddApplicationAsync(_applicant, ApplicationStatus.Round1Booked);
        var slot = await AddSlotAsync(1, At(10), At(11), bookedCount: 1);
        await AssignAsync(slot, _interviewer);
        await AddBookingAsync(application, slot);

        ActAs(_interviewer);
        Assert.Equal(application.Id, (await ApplicationService().GetByIdAsync(application.Id)).Id);

        ActAs(_otherInterviewer);
        await Assert.ThrowsAsync<ForbiddenException>(() => ApplicationService().GetByIdAsync(application.Id));
    }

    [Fact]
    public async Task ListByCampaign_ClubManagerOtherClub_ThrowsForbiddenException()
    {
        await AddApplicationAsync(_applicant, ApplicationStatus.Submitted);

        ActAs(_managerB);
        await Assert.ThrowsAsync<ForbiddenException>(() => ApplicationService().ListByCampaignAsync(_campaign.Id));

        ActAs(_managerA);
        Assert.Single(await ApplicationService().ListByCampaignAsync(_campaign.Id));
    }

    [Fact]
    public async Task RejectForRound1_TransitionsSubmittedToRejected()
    {
        var application = await AddApplicationAsync(_applicant, ApplicationStatus.Submitted);

        ActAs(_admin);
        var dto = await ApplicationService().SetRound1EligibilityAsync(application.Id, new Round1EligibilityRequest(false));

        Assert.Equal(ApplicationStatus.Rejected, dto.Status);
    }

    [Fact]
    public async Task Round1Eligibility_NotSubmitted_ThrowsConflictException()
    {
        var application = await AddApplicationAsync(_applicant, ApplicationStatus.Round1Booked);

        ActAs(_managerA);
        await Assert.ThrowsAsync<ConflictException>(
            () => ApplicationService().SetRound1EligibilityAsync(application.Id, new Round1EligibilityRequest(true)));
    }

    [Fact]
    public async Task Round1Eligibility_ClubManagerOtherClub_ThrowsForbiddenException()
    {
        var application = await AddApplicationAsync(_applicant, ApplicationStatus.Submitted);

        ActAs(_managerB);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => ApplicationService().SetRound1EligibilityAsync(application.Id, new Round1EligibilityRequest(true)));
        Assert.Equal(ApplicationStatus.Submitted, (await _db.Applications.SingleAsync()).Status);
    }

    // ---- Interview slots ----

    [Fact]
    public async Task CreateSlot_Valid_ReturnsSlotWithAllSeatsAvailable()
    {
        ActAs(_managerA);
        var dto = await SlotService().CreateAsync(_campaign.Id, SlotRequest(2, At(14), At(15), capacity: 3));

        Assert.Equal(2, dto.RoundNumber);
        Assert.Equal(3, dto.Capacity);
        Assert.Equal(0, dto.BookedCount);
        Assert.Equal(3, dto.AvailableSeats);
        Assert.Empty(dto.Interviewers);
        Assert.Equal(At(14), (await _db.InterviewSlots.SingleAsync()).StartTimeUtc);
    }

    [Theory]
    [InlineData(3, 10, 11, 1)]
    [InlineData(1, 11, 10, 1)]
    [InlineData(1, 10, 10, 1)]
    [InlineData(1, 10, 11, 0)]
    public async Task CreateSlot_InvalidRoundTimeOrCapacity_ThrowsBadRequestException(int round, int startHour, int endHour, int capacity)
    {
        ActAs(_managerA);
        await Assert.ThrowsAsync<BadRequestException>(
            () => SlotService().CreateAsync(_campaign.Id, SlotRequest(round, At(startHour), At(endHour), capacity)));
    }

    [Fact]
    public async Task ListSlots_FiltersByRound_WithAvailableSeatsAndInterviewerNames()
    {
        var round1 = await AddSlotAsync(1, At(10), At(11), capacity: 3, bookedCount: 1);
        await AddSlotAsync(2, At(14), At(15));
        await AssignAsync(round1, _interviewer);

        ActAs(_managerA);
        var slots = await SlotService().ListByCampaignAsync(_campaign.Id, 1);

        var slot = Assert.Single(slots);
        Assert.Equal(2, slot.AvailableSeats);
        Assert.Equal(_interviewer.FullName, Assert.Single(slot.Interviewers).FullName);

        ActAs(_managerA);
        Assert.Equal(2, (await SlotService().ListByCampaignAsync(_campaign.Id)).Count);
    }

    [Fact]
    public async Task ListSlots_ApplicantWithoutApplicationInCampaign_ThrowsForbiddenException()
    {
        await AddSlotAsync(1, At(10), At(11));
        await AddApplicationAsync(_applicant, ApplicationStatus.ApprovedForRound1);

        ActAs(_otherApplicant);
        await Assert.ThrowsAsync<ForbiddenException>(() => SlotService().ListByCampaignAsync(_campaign.Id));

        ActAs(_applicant);
        Assert.Single(await SlotService().ListByCampaignAsync(_campaign.Id));
    }

    [Fact]
    public async Task ListSlots_ClubManagerOtherClub_ThrowsForbiddenException()
    {
        await AddSlotAsync(1, At(10), At(11));

        ActAs(_managerB);
        await Assert.ThrowsAsync<ForbiddenException>(() => SlotService().ListByCampaignAsync(_campaign.Id));
    }

    [Fact]
    public async Task DeleteSlot_WithBookedSeats_ThrowsConflictException()
    {
        var slot = await AddSlotAsync(1, At(10), At(11), bookedCount: 1);

        ActAs(_managerA);
        await Assert.ThrowsAsync<ConflictException>(() => SlotService().DeleteAsync(slot.Id));
        Assert.Equal(1, await _db.InterviewSlots.CountAsync());
    }

    [Fact]
    public async Task DeleteSlot_WithEvaluations_ThrowsConflictException()
    {
        // Deleting would cascade-delete evaluations (and cancelled bookings) of that slot.
        var application = await AddApplicationAsync(_applicant, ApplicationStatus.Round1Passed);
        var slot = await AddSlotAsync(1, At(10), At(11));
        _db.Evaluations.Add(new Evaluation
        {
            Id = Guid.NewGuid(), ApplicationId = application.Id, InterviewSlotId = slot.Id,
            InterviewerId = _interviewer.Id, RoundNumber = 1, InternalNotes = "note"
        });
        await _db.SaveChangesAsync();

        ActAs(_managerA);
        await Assert.ThrowsAsync<ConflictException>(() => SlotService().DeleteAsync(slot.Id));
    }

    [Fact]
    public async Task DeleteSlot_Empty_RemovesSlotAndAssignments()
    {
        var slot = await AddSlotAsync(1, At(10), At(11));
        await AssignAsync(slot, _interviewer);

        ActAs(_managerB);
        await Assert.ThrowsAsync<ForbiddenException>(() => SlotService().DeleteAsync(slot.Id));

        ActAs(_managerA);
        await SlotService().DeleteAsync(slot.Id);

        Assert.Equal(0, await _db.InterviewSlots.CountAsync());
        Assert.Equal(0, await _db.InterviewerAssignments.CountAsync());
    }

    // ---- Interviewer assignments ----

    [Theory]
    [InlineData("manager")]
    [InlineData("other-club")]
    public async Task AssignInterviewer_TargetNotInterviewerOfCampaignClub_ThrowsBadRequestException(string target)
    {
        var slot = await AddSlotAsync(1, At(10), At(11));
        var userId = target == "manager" ? _managerA.Id : _interviewerClubB.Id;

        ActAs(_managerA);
        await Assert.ThrowsAsync<BadRequestException>(
            () => AssignmentService().AssignAsync(slot.Id, new AssignInterviewerRequest(userId)));
    }

    [Fact]
    public async Task AssignInterviewer_AlreadyAssignedToSlot_ThrowsConflictException()
    {
        var slot = await AddSlotAsync(1, At(10), At(11));
        await AssignAsync(slot, _interviewer);

        ActAs(_managerA);
        await Assert.ThrowsAsync<ConflictException>(
            () => AssignmentService().AssignAsync(slot.Id, new AssignInterviewerRequest(_interviewer.Id)));
    }

    [Fact]
    public async Task AssignInterviewer_ClubManagerOtherClub_ThrowsForbiddenException()
    {
        var slot = await AddSlotAsync(1, At(10), At(11));

        ActAs(_managerB);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => AssignmentService().AssignAsync(slot.Id, new AssignInterviewerRequest(_interviewer.Id)));
    }

    [Fact]
    public async Task AssignInterviewer_Valid_ReturnsAssignmentWithInterviewerInfo()
    {
        var slot = await AddSlotAsync(1, At(10), At(11));

        ActAs(_admin);
        var dto = await AssignmentService().AssignAsync(slot.Id, new AssignInterviewerRequest(_interviewer.Id));

        Assert.Equal(_interviewer.Id, dto.InterviewerId);
        Assert.Equal(_interviewer.FullName, dto.InterviewerName);
        Assert.Equal(_interviewer.Email, dto.InterviewerEmail);
    }

    [Fact]
    public async Task RemoveInterviewer_RemovesAssignment_UnknownThrowsNotFound()
    {
        var slot = await AddSlotAsync(1, At(10), At(11));
        await AssignAsync(slot, _interviewer);

        ActAs(_managerA);
        await AssignmentService().RemoveAsync(slot.Id, _interviewer.Id);
        Assert.Equal(0, await _db.InterviewerAssignments.CountAsync());

        ActAs(_managerA);
        await Assert.ThrowsAsync<NotFoundException>(() => AssignmentService().RemoveAsync(slot.Id, _interviewer.Id));
    }

    [Fact]
    public async Task ListMine_ReturnsAssignedSlotsWithActiveBookedApplicantsAndMyEvaluationFlag()
    {
        var slot = await AddSlotAsync(1, At(10), At(11), capacity: 3, bookedCount: 2);
        var notMine = await AddSlotAsync(1, At(13), At(14));
        await AssignAsync(slot, _interviewer);
        await AssignAsync(notMine, _otherInterviewer);

        var evaluated = await AddApplicationAsync(_applicant, ApplicationStatus.Round1Booked);
        var pending = await AddApplicationAsync(_otherApplicant, ApplicationStatus.Round1Booked);
        await AddBookingAsync(evaluated, slot);
        await AddBookingAsync(pending, slot);
        var third = await AddApplicationAsync(NewUserSaved("cancelled@test.vn"), ApplicationStatus.ApprovedForRound1);
        await AddBookingAsync(third, slot, BookingStatus.Cancelled);
        _db.Evaluations.Add(new Evaluation
        {
            Id = Guid.NewGuid(), ApplicationId = evaluated.Id, InterviewSlotId = slot.Id,
            InterviewerId = _interviewer.Id, RoundNumber = 1, InternalNotes = "ok"
        });
        await _db.SaveChangesAsync();

        ActAs(_interviewer);
        var mine = await AssignmentService().ListMineAsync();

        var assigned = Assert.Single(mine);
        Assert.Equal(slot.Id, assigned.SlotId);
        Assert.Equal(_campaign.Title, assigned.CampaignTitle);
        Assert.Equal(2, assigned.Applicants.Count);
        Assert.True(assigned.Applicants.Single(a => a.ApplicationId == evaluated.Id).HasMyEvaluation);
        Assert.False(assigned.Applicants.Single(a => a.ApplicationId == pending.Id).HasMyEvaluation);
    }

    [Fact]
    public async Task ListMine_NonInterviewer_ThrowsForbiddenException()
    {
        ActAs(_applicant);
        await Assert.ThrowsAsync<ForbiddenException>(() => AssignmentService().ListMineAsync());
    }

    // ---- Helpers ----

    private ApplicationService ApplicationService() => new(_db, _currentUser);

    private InterviewSlotService SlotService() => new(_db, _currentUser);

    private InterviewerAssignmentService AssignmentService() => new(_db, _currentUser);

    private DateTime At(int hour, int minute = 0) => _day.AddHours(hour).AddMinutes(minute);

    private static CreateApplicationRequest ApplyRequest(Guid campaignId) =>
        new(campaignId, "Muốn tham gia CLB", null);

    private static CreateInterviewSlotRequest SlotRequest(int round, DateTime start, DateTime end, int capacity = 2) =>
        new(round, start, end, "P.101", capacity);

    private void ActAs(User user)
    {
        _currentUser.UserId = user.Id;
        _currentUser.Role = user.Role;
        _currentUser.ClubId = user.ClubId;
        _db.ChangeTracker.Clear();
    }

    private Campaign NewCampaign(string title, CampaignStatus status, DateTime deadlineUtc) => new()
    {
        Id = Guid.NewGuid(),
        ClubId = _clubA.Id,
        Title = title,
        Status = status,
        ApplicationDeadlineUtc = deadlineUtc
    };

    private async Task<ApplicationEntity> AddApplicationAsync(User applicant, ApplicationStatus status)
    {
        var application = new ApplicationEntity
        {
            Id = Guid.NewGuid(),
            CampaignId = _campaign.Id,
            ApplicantId = applicant.Id,
            Motivation = "Muốn tham gia",
            Status = status
        };
        _db.Applications.Add(application);
        await _db.SaveChangesAsync();
        return application;
    }

    private async Task<InterviewSlot> AddSlotAsync(int round, DateTime start, DateTime end, int capacity = 2, int bookedCount = 0)
    {
        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = _campaign.Id, RoundNumber = round,
            StartTimeUtc = start, EndTimeUtc = end, Location = "P.101", Capacity = capacity, BookedCount = bookedCount
        };
        _db.InterviewSlots.Add(slot);
        await _db.SaveChangesAsync();
        return slot;
    }

    private async Task AssignAsync(InterviewSlot slot, User interviewer)
    {
        _db.InterviewerAssignments.Add(new InterviewerAssignment
        {
            Id = Guid.NewGuid(), InterviewSlotId = slot.Id, InterviewerId = interviewer.Id
        });
        await _db.SaveChangesAsync();
    }

    private async Task AddBookingAsync(ApplicationEntity application, InterviewSlot slot, BookingStatus status = BookingStatus.Active)
    {
        _db.Bookings.Add(new Booking
        {
            Id = Guid.NewGuid(), ApplicationId = application.Id, InterviewSlotId = slot.Id,
            RoundNumber = slot.RoundNumber, Status = status
        });
        await _db.SaveChangesAsync();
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

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; }
        public UserRole Role { get; set; }
        public Guid? ClubId { get; set; }
        public bool IsAuthenticated => UserId != Guid.Empty;
    }
}
