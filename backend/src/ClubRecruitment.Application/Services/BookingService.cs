using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// Conflict-free 2-round booking. Every seat change runs in a database transaction that first
/// row-locks the affected <see cref="InterviewSlot"/> rows (in ascending Id order, so two
/// reschedules in opposite directions cannot deadlock), and only then reads BookedCount and
/// checks capacity. Concurrent bookers of the same slot are therefore serialized: the last seat
/// can be taken exactly once.
/// </summary>
public sealed class BookingService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IBookingService
{
    internal const string SlotFullMessage = "Ca phỏng vấn đã hết chỗ.";

    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<BookingDto> BookAsync(CreateBookingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureApplicant();

        await EnsureOwnApplicationAsync(request.ApplicationId, cancellationToken);

        Guid bookingId;
        await using (var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            await LockSlotsAsync([request.InterviewSlotId], cancellationToken);

            var slot = await _dbContext.InterviewSlots.SingleAsync(s => s.Id == request.InterviewSlotId, cancellationToken);
            var application = await _dbContext.Applications.SingleAsync(a => a.Id == request.ApplicationId, cancellationToken);

            if (slot.CampaignId != application.CampaignId)
            {
                throw new BadRequestException("The interview slot does not belong to this application's campaign.");
            }

            EnsureCanBook(slot.RoundNumber, application.Status);
            EnsureNotStarted(slot);

            var alreadyBooked = await _dbContext.Bookings
                .AnyAsync(b => b.ApplicationId == application.Id
                    && b.RoundNumber == slot.RoundNumber
                    && b.Status == BookingStatus.Active, cancellationToken);
            if (alreadyBooked)
            {
                throw new ConflictException($"You already have a round {slot.RoundNumber} booking; reschedule it instead.");
            }

            await EnsureNoOverlappingBookingAsync(slot, excludeBookingId: null, cancellationToken);
            EnsureSeatAvailable(slot);

            var booking = new Booking
            {
                Id = Guid.NewGuid(),
                ApplicationId = application.Id,
                InterviewSlotId = slot.Id,
                RoundNumber = slot.RoundNumber,
                Status = BookingStatus.Active
            };
            _dbContext.Bookings.Add(booking);
            slot.BookedCount += 1;
            application.Status = slot.RoundNumber == 1 ? ApplicationStatus.Round1Booked : ApplicationStatus.Round2Booked;

            await SaveOrConflictAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            bookingId = booking.Id;
        }

        return await GetDtoAsync(bookingId, cancellationToken);
    }

    public async Task<BookingDto> RescheduleAsync(Guid bookingId, RescheduleBookingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureApplicant();

        var original = await LoadOwnActiveBookingAsync(bookingId, cancellationToken);
        if (original.InterviewSlotId == request.NewInterviewSlotId)
        {
            throw new BadRequestException("The booking is already in this interview slot.");
        }

        await using (var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            await LockSlotsAsync([original.InterviewSlotId, request.NewInterviewSlotId], cancellationToken);

            var booking = await _dbContext.Bookings.SingleAsync(b => b.Id == bookingId, cancellationToken);
            if (booking.Status != BookingStatus.Active || booking.InterviewSlotId != original.InterviewSlotId)
            {
                throw new ConflictException("This booking was changed by another request; please reload and try again.");
            }

            var application = await _dbContext.Applications.SingleAsync(a => a.Id == booking.ApplicationId, cancellationToken);
            var oldSlot = await _dbContext.InterviewSlots.SingleAsync(s => s.Id == booking.InterviewSlotId, cancellationToken);
            var newSlot = await _dbContext.InterviewSlots.SingleAsync(s => s.Id == request.NewInterviewSlotId, cancellationToken);

            if (newSlot.CampaignId != application.CampaignId)
            {
                throw new BadRequestException("The interview slot does not belong to this application's campaign.");
            }

            if (newSlot.RoundNumber != booking.RoundNumber)
            {
                throw new ConflictException($"A round {booking.RoundNumber} booking can only move to another round {booking.RoundNumber} slot.");
            }

            EnsureBookedForRound(booking.RoundNumber, application.Status);
            await EnsureNotEvaluatedAsync(application.Id, booking.RoundNumber, cancellationToken);
            EnsureNotStarted(newSlot);
            await EnsureNoOverlappingBookingAsync(newSlot, excludeBookingId: booking.Id, cancellationToken);
            EnsureSeatAvailable(newSlot);

            oldSlot.BookedCount -= 1;
            newSlot.BookedCount += 1;
            booking.InterviewSlotId = newSlot.Id;

            await SaveOrConflictAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await GetDtoAsync(bookingId, cancellationToken);
    }

    public async Task CancelAsync(Guid bookingId, CancellationToken cancellationToken = default)
    {
        EnsureApplicant();

        var original = await LoadOwnActiveBookingAsync(bookingId, cancellationToken);

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await LockSlotsAsync([original.InterviewSlotId], cancellationToken);

        var booking = await _dbContext.Bookings.SingleAsync(b => b.Id == bookingId, cancellationToken);
        if (booking.Status != BookingStatus.Active || booking.InterviewSlotId != original.InterviewSlotId)
        {
            throw new ConflictException("This booking was changed by another request; please reload and try again.");
        }

        var application = await _dbContext.Applications.SingleAsync(a => a.Id == booking.ApplicationId, cancellationToken);
        var slot = await _dbContext.InterviewSlots.SingleAsync(s => s.Id == booking.InterviewSlotId, cancellationToken);

        EnsureBookedForRound(booking.RoundNumber, application.Status);
        await EnsureNotEvaluatedAsync(application.Id, booking.RoundNumber, cancellationToken);

        booking.Status = BookingStatus.Cancelled;
        slot.BookedCount -= 1;
        application.Status = booking.RoundNumber == 1 ? ApplicationStatus.ApprovedForRound1 : ApplicationStatus.Round1Passed;

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BookingDto>> ListMineAsync(CancellationToken cancellationToken = default)
    {
        EnsureApplicant();

        var applicantId = _currentUser.UserId;
        var bookings = await ProjectToDto(_dbContext.Bookings.Where(b => b.Application.ApplicantId == applicantId))
            .ToListAsync(cancellationToken);

        return bookings
            .OrderBy(b => b.RoundNumber)
            .ThenBy(b => b.StartTimeUtc)
            .ToList();
    }

    /// <summary>
    /// Row-locks the slots in ascending Id order with a no-op UPDATE inside the current transaction.
    /// In PostgreSQL an UPDATE takes the same exclusive row lock as SELECT ... FOR UPDATE and holds it
    /// until commit/rollback; it only needs core EF Core APIs, so the Application layer stays provider-agnostic.
    /// </summary>
    private async Task LockSlotsAsync(IEnumerable<Guid> slotIds, CancellationToken cancellationToken)
    {
        foreach (var slotId in slotIds.Distinct().Order())
        {
            var locked = await _dbContext.InterviewSlots
                .Where(s => s.Id == slotId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.BookedCount, s => s.BookedCount), cancellationToken);
            if (locked == 0)
            {
                throw new NotFoundException("Interview slot not found.");
            }
        }
    }

    private void EnsureApplicant()
    {
        if (_currentUser.Role != UserRole.Applicant)
        {
            throw new ForbiddenException("Only applicants can manage interview bookings.");
        }
    }

    private async Task EnsureOwnApplicationAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var applicantId = await _dbContext.Applications
            .AsNoTracking()
            .Where(a => a.Id == applicationId)
            .Select(a => (Guid?)a.ApplicantId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Application not found.");

        if (applicantId != _currentUser.UserId)
        {
            throw new ForbiddenException("You can only book interviews for your own application.");
        }
    }

    private async Task<OwnedBooking> LoadOwnActiveBookingAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var booking = await _dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.Id == bookingId)
            .Select(b => new OwnedBooking(b.InterviewSlotId, b.Application.ApplicantId, b.Status))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Booking not found.");

        if (booking.ApplicantId != _currentUser.UserId)
        {
            throw new ForbiddenException("You can only manage your own bookings.");
        }

        if (booking.Status != BookingStatus.Active)
        {
            throw new ConflictException("This booking has already been cancelled.");
        }

        return booking;
    }

    /// <summary>Strict round gate for a new booking: round 1 needs ApprovedForRound1, round 2 needs Round1Passed.</summary>
    private static void EnsureCanBook(int roundNumber, ApplicationStatus status)
    {
        var required = roundNumber == 1 ? ApplicationStatus.ApprovedForRound1 : ApplicationStatus.Round1Passed;
        if (status != required)
        {
            throw new ConflictException(
                $"A round {roundNumber} slot can only be booked in status {required} (current: {status}).");
        }
    }

    /// <summary>Reschedule/cancel gate: the round must still be booked and not yet decided.</summary>
    private static void EnsureBookedForRound(int roundNumber, ApplicationStatus status)
    {
        var required = roundNumber == 1 ? ApplicationStatus.Round1Booked : ApplicationStatus.Round2Booked;
        if (status != required)
        {
            throw new ConflictException(
                $"A round {roundNumber} booking can only be changed in status {required} (current: {status}).");
        }
    }

    private async Task EnsureNotEvaluatedAsync(Guid applicationId, int roundNumber, CancellationToken cancellationToken)
    {
        var evaluated = await _dbContext.Evaluations
            .AnyAsync(e => e.ApplicationId == applicationId && e.RoundNumber == roundNumber, cancellationToken);
        if (evaluated)
        {
            throw new ConflictException("This interview has already been evaluated and can no longer be changed.");
        }
    }

    private static void EnsureNotStarted(InterviewSlot slot)
    {
        if (slot.StartTimeUtc <= DateTime.UtcNow)
        {
            throw new ConflictException("This interview slot has already started.");
        }
    }

    private static void EnsureSeatAvailable(InterviewSlot slot)
    {
        if (slot.BookedCount >= slot.Capacity)
        {
            throw new ConflictException(SlotFullMessage);
        }
    }

    /// <summary>The applicant may not hold two active bookings whose times overlap (half-open intervals).</summary>
    private async Task EnsureNoOverlappingBookingAsync(InterviewSlot target, Guid? excludeBookingId, CancellationToken cancellationToken)
    {
        var applicantId = _currentUser.UserId;
        var hasOverlap = await _dbContext.Bookings
            .Where(b => b.Status == BookingStatus.Active
                && b.Application.ApplicantId == applicantId
                && (excludeBookingId == null || b.Id != excludeBookingId))
            .AnyAsync(b => b.InterviewSlot.StartTimeUtc < target.EndTimeUtc
                && target.StartTimeUtc < b.InterviewSlot.EndTimeUtc, cancellationToken);

        if (hasOverlap)
        {
            throw new ConflictException("You already have another interview booked at an overlapping time.");
        }
    }

    private async Task SaveOrConflictAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The filtered unique index (ApplicationId, RoundNumber) WHERE Status = Active caught a
            // concurrent second booking of the same round (e.g. a double submit); the transaction rolls back.
            throw new ConflictException("This application already has an active booking for this round.");
        }
    }

    private async Task<BookingDto> GetDtoAsync(Guid bookingId, CancellationToken cancellationToken) =>
        await ProjectToDto(_dbContext.Bookings.Where(b => b.Id == bookingId)).SingleAsync(cancellationToken);

    private static IQueryable<BookingDto> ProjectToDto(IQueryable<Booking> query) =>
        query
            .AsNoTracking()
            .Select(b => new BookingDto(
                b.Id,
                b.ApplicationId,
                b.Application.CampaignId,
                b.Application.Campaign.Title,
                b.InterviewSlotId,
                b.RoundNumber,
                b.InterviewSlot.StartTimeUtc,
                b.InterviewSlot.EndTimeUtc,
                b.InterviewSlot.Location,
                b.Status,
                b.CreatedAtUtc));

    private sealed record OwnedBooking(Guid InterviewSlotId, Guid ApplicantId, BookingStatus Status);
}
