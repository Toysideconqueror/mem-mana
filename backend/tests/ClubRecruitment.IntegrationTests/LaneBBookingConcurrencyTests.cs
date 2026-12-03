using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.IntegrationTests;

/// <summary>
/// Runs against a real PostgreSQL server (row locks, filtered unique index, check constraints).
/// Server: env CLUBPASS_TEST_POSTGRES (default Host=localhost;Port=5432;Username=postgres;Password=postgres,
/// i.e. `docker compose up -d postgres`). Each test class run creates and drops its own database.
/// </summary>
public sealed class LaneBBookingConcurrencyTests : IAsyncLifetime
{
    private const string DefaultServer = "Host=localhost;Port=5432;Username=postgres;Password=postgres";

    private string _connectionString = null!;
    private AppDbContext _db = null!;

    private Club _club = null!;
    private Campaign _campaign = null!;
    private Campaign _otherCampaign = null!;
    private DateTime _day;

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable("CLUBPASS_TEST_POSTGRES") ?? DefaultServer;
        _connectionString = $"{server};Database=clubpass_it_{Guid.NewGuid():N}";
        _db = NewContext();
        await _db.Database.MigrateAsync();

        _day = DateTime.SpecifyKind(DateTime.UtcNow.Date.AddDays(10), DateTimeKind.Utc);
        _club = new Club { Id = Guid.NewGuid(), Name = "Club A", Slug = "club-a" };
        _campaign = NewCampaign("Tuyển K20");
        _otherCampaign = NewCampaign("Tuyển ban truyền thông");
        _db.Clubs.Add(_club);
        _db.Campaigns.AddRange(_campaign, _otherCampaign);
        await _db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    // ---- Required by plan (Task 5, Step 1) ----

    [Theory]
    [InlineData(ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.ApprovedForRound1)]
    [InlineData(ApplicationStatus.Round1Booked)]
    [InlineData(ApplicationStatus.Round1Failed)]
    public async Task BookSlot_Round2BeforeRound1Passed_ThrowsConflictException(ApplicationStatus status)
    {
        var (applicant, application) = await AddApplicantAsync("a", status);
        var round2 = await AddSlotAsync(2, At(14), At(15));

        await Assert.ThrowsAsync<ConflictException>(
            () => Book(applicant, application.Id, round2.Id));

        Assert.Equal(0, await CountActiveBookingsAsync(round2.Id));
        Assert.Equal(0, (await ReloadSlotAsync(round2.Id)).BookedCount);
    }

    [Fact]
    public async Task BookSlot_ApplicantHasOverlappingActiveBooking_ThrowsConflictException()
    {
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var otherApplication = await AddApplicationAsync(applicant, _otherCampaign, ApplicationStatus.ApprovedForRound1);
        var otherSlot = await AddSlotAsync(1, At(10), At(11), campaign: _otherCampaign);
        await Book(applicant, otherApplication.Id, otherSlot.Id);

        var overlapping = await AddSlotAsync(1, At(10, 30), At(11, 30));
        await Assert.ThrowsAsync<ConflictException>(() => Book(applicant, application.Id, overlapping.Id));

        // Back-to-back (11:00 right after 10:00-11:00) is fine.
        var adjacent = await AddSlotAsync(1, At(11), At(12));
        var booking = await Book(applicant, application.Id, adjacent.Id);
        Assert.Equal(adjacent.Id, booking.InterviewSlotId);
    }

    [Fact]
    public async Task BookSlot_TwoApplicantsConcurrentLastSeat_StrictlyOneSucceedsAndOneGetsConflict()
    {
        var slot = await AddSlotAsync(1, At(10), At(11), capacity: 1);
        var (applicantA, applicationA) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var (applicantB, applicationB) = await AddApplicantAsync("b", ApplicationStatus.ApprovedForRound1);

        var outcomes = await Task.WhenAll(
            TryBookAsync(applicantA, applicationA.Id, slot.Id),
            TryBookAsync(applicantB, applicationB.Id, slot.Id));

        Assert.Equal(1, outcomes.Count(o => o is null));
        var failure = Assert.Single(outcomes, o => o is not null);
        var conflict = Assert.IsType<ConflictException>(failure);
        Assert.Equal("Ca phỏng vấn đã hết chỗ.", conflict.Message);

        Assert.Equal(1, (await ReloadSlotAsync(slot.Id)).BookedCount);
        Assert.Equal(1, await CountActiveBookingsAsync(slot.Id));
    }

    [Fact]
    public async Task RescheduleBooking_ReleasesOldSeatAndClaimsNewSeatAtomically()
    {
        var oldSlot = await AddSlotAsync(1, At(10), At(11), capacity: 1);
        var newSlot = await AddSlotAsync(1, At(13), At(14), capacity: 1);
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var booking = await Book(applicant, application.Id, oldSlot.Id);

        var moved = await Service(applicant).RescheduleAsync(booking.Id, new RescheduleBookingRequest(newSlot.Id));

        Assert.Equal(booking.Id, moved.Id);
        Assert.Equal(newSlot.Id, moved.InterviewSlotId);
        Assert.Equal(0, (await ReloadSlotAsync(oldSlot.Id)).BookedCount);
        Assert.Equal(1, (await ReloadSlotAsync(newSlot.Id)).BookedCount);
        Assert.Equal(ApplicationStatus.Round1Booked, (await ReloadApplicationAsync(application.Id)).Status);

        // The released seat is immediately bookable by someone else.
        var (other, otherApplication) = await AddApplicantAsync("b", ApplicationStatus.ApprovedForRound1);
        await Book(other, otherApplication.Id, oldSlot.Id);
        Assert.Equal(1, (await ReloadSlotAsync(oldSlot.Id)).BookedCount);
    }

    // ---- Booking ----

    [Fact]
    public async Task BookSlot_Round1Approved_CreatesBookingAndMovesToRound1Booked()
    {
        var slot = await AddSlotAsync(1, At(10), At(11), capacity: 2);
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);

        var booking = await Book(applicant, application.Id, slot.Id);

        Assert.Equal(1, booking.RoundNumber);
        Assert.Equal(BookingStatus.Active, booking.Status);
        Assert.Equal(_campaign.Title, booking.CampaignTitle);
        Assert.Equal("P.101", booking.Location);
        Assert.Equal(DateTimeKind.Utc, booking.StartTimeUtc.Kind);
        Assert.Equal(1, (await ReloadSlotAsync(slot.Id)).BookedCount);
        Assert.Equal(ApplicationStatus.Round1Booked, (await ReloadApplicationAsync(application.Id)).Status);
    }

    [Fact]
    public async Task BookSlot_Round2AfterRound1Passed_MovesToRound2Booked()
    {
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.Round1Passed);
        var round2 = await AddSlotAsync(2, At(14), At(15));

        var booking = await Book(applicant, application.Id, round2.Id);

        Assert.Equal(2, booking.RoundNumber);
        Assert.Equal(ApplicationStatus.Round2Booked, (await ReloadApplicationAsync(application.Id)).Status);
    }

    [Fact]
    public async Task BookSlot_FullSlot_ThrowsConflictWithSoldOutMessage()
    {
        var slot = await AddSlotAsync(1, At(10), At(11), capacity: 1);
        var (a, applicationA) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var (b, applicationB) = await AddApplicantAsync("b", ApplicationStatus.ApprovedForRound1);
        await Book(a, applicationA.Id, slot.Id);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Book(b, applicationB.Id, slot.Id));

        Assert.Equal("Ca phỏng vấn đã hết chỗ.", ex.Message);
        Assert.Equal(ApplicationStatus.ApprovedForRound1, (await ReloadApplicationAsync(applicationB.Id)).Status);
    }

    [Fact]
    public async Task BookSlot_AlreadyBookedThisRound_ThrowsConflictException()
    {
        var first = await AddSlotAsync(1, At(10), At(11));
        var second = await AddSlotAsync(1, At(13), At(14));
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        await Book(applicant, application.Id, first.Id);

        await Assert.ThrowsAsync<ConflictException>(() => Book(applicant, application.Id, second.Id));
        Assert.Equal(0, (await ReloadSlotAsync(second.Id)).BookedCount);
    }

    [Fact]
    public async Task BookSlot_SameApplicationConcurrentDoubleSubmit_OnlyOneBookingAndOneSeat()
    {
        var slotA = await AddSlotAsync(1, At(10), At(11), capacity: 5);
        var slotB = await AddSlotAsync(1, At(13), At(14), capacity: 5);
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);

        var outcomes = await Task.WhenAll(
            TryBookAsync(applicant, application.Id, slotA.Id),
            TryBookAsync(applicant, application.Id, slotB.Id));

        Assert.Equal(1, outcomes.Count(o => o is null));
        Assert.IsType<ConflictException>(Assert.Single(outcomes, o => o is not null));
        Assert.Equal(1, (await ReloadSlotAsync(slotA.Id)).BookedCount + (await ReloadSlotAsync(slotB.Id)).BookedCount);
        Assert.Equal(1, await _db.Bookings.CountAsync(b => b.ApplicationId == application.Id && b.Status == BookingStatus.Active));
    }

    [Fact]
    public async Task BookSlot_ManyApplicantsConcurrent_NeverExceedsCapacity()
    {
        const int capacity = 3;
        const int contenders = 12;
        var slot = await AddSlotAsync(1, At(10), At(11), capacity: capacity);
        var applicants = new List<(User User, ApplicationEntity Application)>();
        for (var i = 0; i < contenders; i++)
        {
            applicants.Add(await AddApplicantAsync($"c{i}", ApplicationStatus.ApprovedForRound1));
        }

        var outcomes = await Task.WhenAll(applicants.Select(a => TryBookAsync(a.User, a.Application.Id, slot.Id)));

        Assert.Equal(capacity, outcomes.Count(o => o is null));
        Assert.All(outcomes.Where(o => o is not null), o => Assert.IsType<ConflictException>(o));
        Assert.Equal(capacity, (await ReloadSlotAsync(slot.Id)).BookedCount);
        Assert.Equal(capacity, await CountActiveBookingsAsync(slot.Id));
    }

    [Fact]
    public async Task BookSlot_OtherApplicantsApplication_ThrowsForbiddenException()
    {
        var slot = await AddSlotAsync(1, At(10), At(11));
        var (_, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var (intruder, _) = await AddApplicantAsync("b", ApplicationStatus.ApprovedForRound1);

        await Assert.ThrowsAsync<ForbiddenException>(() => Book(intruder, application.Id, slot.Id));
        Assert.Equal(0, (await ReloadSlotAsync(slot.Id)).BookedCount);
    }

    [Fact]
    public async Task BookSlot_SlotOfAnotherCampaign_ThrowsBadRequestException()
    {
        var foreignSlot = await AddSlotAsync(1, At(10), At(11), campaign: _otherCampaign);
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);

        await Assert.ThrowsAsync<BadRequestException>(() => Book(applicant, application.Id, foreignSlot.Id));
    }

    [Fact]
    public async Task BookSlot_SlotAlreadyStarted_ThrowsConflictException()
    {
        var past = DateTime.SpecifyKind(DateTime.UtcNow.AddHours(-1), DateTimeKind.Utc);
        var slot = await AddSlotAsync(1, past, past.AddHours(2));
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);

        await Assert.ThrowsAsync<ConflictException>(() => Book(applicant, application.Id, slot.Id));
    }

    // ---- Reschedule ----

    [Fact]
    public async Task RescheduleBooking_ToFullSlot_ThrowsConflictAndKeepsOldSeat()
    {
        var oldSlot = await AddSlotAsync(1, At(10), At(11));
        var fullSlot = await AddSlotAsync(1, At(13), At(14), capacity: 1);
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var (other, otherApplication) = await AddApplicantAsync("b", ApplicationStatus.ApprovedForRound1);
        var booking = await Book(applicant, application.Id, oldSlot.Id);
        await Book(other, otherApplication.Id, fullSlot.Id);

        var ex = await Assert.ThrowsAsync<ConflictException>(
            () => Service(applicant).RescheduleAsync(booking.Id, new RescheduleBookingRequest(fullSlot.Id)));

        Assert.Equal("Ca phỏng vấn đã hết chỗ.", ex.Message);
        Assert.Equal(1, (await ReloadSlotAsync(oldSlot.Id)).BookedCount);
        Assert.Equal(oldSlot.Id, (await _db.Bookings.AsNoTracking().SingleAsync(b => b.Id == booking.Id)).InterviewSlotId);
    }

    [Fact]
    public async Task RescheduleBooking_ToOtherRound_ThrowsConflictException()
    {
        var round1 = await AddSlotAsync(1, At(10), At(11));
        var round2 = await AddSlotAsync(2, At(14), At(15));
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var booking = await Book(applicant, application.Id, round1.Id);

        await Assert.ThrowsAsync<ConflictException>(
            () => Service(applicant).RescheduleAsync(booking.Id, new RescheduleBookingRequest(round2.Id)));
    }

    [Fact]
    public async Task RescheduleBooking_AfterEvaluationSubmitted_ThrowsConflictException()
    {
        var oldSlot = await AddSlotAsync(1, At(10), At(11));
        var newSlot = await AddSlotAsync(1, At(13), At(14));
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var booking = await Book(applicant, application.Id, oldSlot.Id);
        await AddEvaluationAsync(application, oldSlot);

        await Assert.ThrowsAsync<ConflictException>(
            () => Service(applicant).RescheduleAsync(booking.Id, new RescheduleBookingRequest(newSlot.Id)));
        Assert.Equal(1, (await ReloadSlotAsync(oldSlot.Id)).BookedCount);
    }

    [Fact]
    public async Task RescheduleBooking_TwoApplicantsSwapSlotsConcurrently_BothSucceedWithoutDeadlock()
    {
        var slot1 = await AddSlotAsync(1, At(10), At(11), capacity: 2);
        var slot2 = await AddSlotAsync(1, At(13), At(14), capacity: 2);
        var (a, applicationA) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var (b, applicationB) = await AddApplicantAsync("b", ApplicationStatus.ApprovedForRound1);
        var bookingA = await Book(a, applicationA.Id, slot1.Id);
        var bookingB = await Book(b, applicationB.Id, slot2.Id);

        await Task.WhenAll(
            Task.Run(() => Service(a).RescheduleAsync(bookingA.Id, new RescheduleBookingRequest(slot2.Id))),
            Task.Run(() => Service(b).RescheduleAsync(bookingB.Id, new RescheduleBookingRequest(slot1.Id))));

        Assert.Equal(1, (await ReloadSlotAsync(slot1.Id)).BookedCount);
        Assert.Equal(1, (await ReloadSlotAsync(slot2.Id)).BookedCount);
    }

    // ---- Cancel & list ----

    [Theory]
    [InlineData(1, ApplicationStatus.ApprovedForRound1, ApplicationStatus.ApprovedForRound1)]
    [InlineData(2, ApplicationStatus.Round1Passed, ApplicationStatus.Round1Passed)]
    public async Task CancelBooking_ReleasesSeatAndRollsBackStatus(int round, ApplicationStatus start, ApplicationStatus expectedAfterCancel)
    {
        var slot = await AddSlotAsync(round, At(10), At(11));
        var (applicant, application) = await AddApplicantAsync("a", start);
        var booking = await Book(applicant, application.Id, slot.Id);

        await Service(applicant).CancelAsync(booking.Id);

        Assert.Equal(0, (await ReloadSlotAsync(slot.Id)).BookedCount);
        Assert.Equal(BookingStatus.Cancelled, (await _db.Bookings.AsNoTracking().SingleAsync(b => b.Id == booking.Id)).Status);
        Assert.Equal(expectedAfterCancel, (await ReloadApplicationAsync(application.Id)).Status);

        // The application can book again after cancelling (filtered unique index only covers active bookings).
        var rebooked = await Book(applicant, application.Id, slot.Id);
        Assert.Equal(BookingStatus.Active, rebooked.Status);
    }

    [Fact]
    public async Task CancelBooking_AfterRound1Decided_ThrowsConflictException()
    {
        var slot = await AddSlotAsync(1, At(10), At(11));
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var booking = await Book(applicant, application.Id, slot.Id);
        await SetStatusAsync(application.Id, ApplicationStatus.Round1Passed);

        await Assert.ThrowsAsync<ConflictException>(() => Service(applicant).CancelAsync(booking.Id));
        Assert.Equal(1, (await ReloadSlotAsync(slot.Id)).BookedCount);
    }

    [Fact]
    public async Task CancelBooking_OtherApplicant_ThrowsForbiddenException()
    {
        var slot = await AddSlotAsync(1, At(10), At(11));
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var (intruder, _) = await AddApplicantAsync("b", ApplicationStatus.ApprovedForRound1);
        var booking = await Book(applicant, application.Id, slot.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => Service(intruder).CancelAsync(booking.Id));
    }

    [Fact]
    public async Task ListMine_ReturnsOnlyCurrentApplicantsBookings()
    {
        var slot = await AddSlotAsync(1, At(10), At(11), capacity: 2);
        var (applicant, application) = await AddApplicantAsync("a", ApplicationStatus.ApprovedForRound1);
        var (other, otherApplication) = await AddApplicantAsync("b", ApplicationStatus.ApprovedForRound1);
        await Book(applicant, application.Id, slot.Id);
        await Book(other, otherApplication.Id, slot.Id);

        var mine = await Service(applicant).ListMineAsync();

        var booking = Assert.Single(mine);
        Assert.Equal(application.Id, booking.ApplicationId);
    }

    // ---- Helpers ----

    private AppDbContext NewContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString, npgsql => npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName))
            .Options);

    /// <summary>A fresh DbContext per call, like one HTTP request.</summary>
    private BookingService Service(User user) => new(NewContext(), new FakeCurrentUser(user));

    private Task<BookingDto> Book(User applicant, Guid applicationId, Guid slotId) =>
        Service(applicant).BookAsync(new CreateBookingRequest(applicationId, slotId));

    private Task<Exception?> TryBookAsync(User applicant, Guid applicationId, Guid slotId) =>
        Task.Run(async () =>
        {
            try
            {
                await Book(applicant, applicationId, slotId);
                return (Exception?)null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        });

    private DateTime At(int hour, int minute = 0) => _day.AddHours(hour).AddMinutes(minute);

    private Campaign NewCampaign(string title) => new()
    {
        Id = Guid.NewGuid(),
        ClubId = _club.Id,
        Title = title,
        Status = CampaignStatus.Open,
        ApplicationDeadlineUtc = DateTime.UtcNow.AddDays(7)
    };

    private async Task<InterviewSlot> AddSlotAsync(int round, DateTime start, DateTime end, int capacity = 2, Campaign? campaign = null)
    {
        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(), CampaignId = (campaign ?? _campaign).Id, RoundNumber = round,
            StartTimeUtc = start, EndTimeUtc = end, Location = "P.101", Capacity = capacity
        };
        _db.InterviewSlots.Add(slot);
        await _db.SaveChangesAsync();
        return slot;
    }

    private async Task<(User User, ApplicationEntity Application)> AddApplicantAsync(string name, ApplicationStatus status)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{name}-{Guid.NewGuid():N}@test.vn",
            FullName = $"Applicant {name}",
            PasswordHash = "hashed",
            Role = UserRole.Applicant
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return (user, await AddApplicationAsync(user, _campaign, status));
    }

    private async Task<ApplicationEntity> AddApplicationAsync(User applicant, Campaign campaign, ApplicationStatus status)
    {
        var application = new ApplicationEntity
        {
            Id = Guid.NewGuid(), CampaignId = campaign.Id, ApplicantId = applicant.Id,
            Motivation = "Muốn tham gia", Status = status
        };
        _db.Applications.Add(application);
        await _db.SaveChangesAsync();
        return application;
    }

    private async Task AddEvaluationAsync(ApplicationEntity application, InterviewSlot slot)
    {
        var interviewer = new User
        {
            Id = Guid.NewGuid(), Email = $"iv-{Guid.NewGuid():N}@test.vn", FullName = "Interviewer",
            PasswordHash = "hashed", Role = UserRole.Interviewer, ClubId = _club.Id
        };
        _db.Users.Add(interviewer);
        _db.Evaluations.Add(new Evaluation
        {
            Id = Guid.NewGuid(), ApplicationId = application.Id, InterviewSlotId = slot.Id,
            InterviewerId = interviewer.Id, RoundNumber = slot.RoundNumber, InternalNotes = "note"
        });
        await _db.SaveChangesAsync();
    }

    private async Task SetStatusAsync(Guid applicationId, ApplicationStatus status)
    {
        await _db.Applications.Where(a => a.Id == applicationId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, status));
    }

    private Task<InterviewSlot> ReloadSlotAsync(Guid slotId) =>
        _db.InterviewSlots.AsNoTracking().SingleAsync(s => s.Id == slotId);

    private Task<ApplicationEntity> ReloadApplicationAsync(Guid applicationId) =>
        _db.Applications.AsNoTracking().SingleAsync(a => a.Id == applicationId);

    private Task<int> CountActiveBookingsAsync(Guid slotId) =>
        _db.Bookings.CountAsync(b => b.InterviewSlotId == slotId && b.Status == BookingStatus.Active);

    private sealed class FakeCurrentUser(User user) : ICurrentUserService
    {
        public Guid UserId { get; } = user.Id;
        public UserRole Role { get; } = user.Role;
        public Guid? ClubId { get; } = user.ClubId;
        public bool IsAuthenticated => true;
    }
}
