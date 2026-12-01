using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class BookingService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext,
    IApplicantEmailService? emailService = null,
    ICalendarSyncService? calendarSyncService = null) : IBookingService
{
    private static readonly SemaphoreSlim InProcessLock = new(1, 1);

    public async Task<BookingResponse> BookSlotAsync(
        string rawToken,
        CreateBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await ApplicationTokenHelper.VerifyAndResolveTokenAsync(dbContext, rawToken, cancellationToken);
        var app = accessToken.Application!;
        var campaign = app.Campaign!;
        var utcNow = DateTime.UtcNow;

        var passedRound1 = await dbContext.RoundResults
            .AsNoTracking()
            .AnyAsync(
                rr => rr.ApplicationId == app.Id
                    && rr.IsPublished
                    && rr.Decision == RoundDecision.PASS
                    && rr.CampaignRound != null
                    && rr.CampaignRound.RoundType == CampaignRoundType.SCREENING,
                cancellationToken);

        if (!passedRound1)
        {
            throw new ForbiddenException("Only applicants who passed Round 1 can book an interview.", "ROUND1_NOT_PASSED");
        }

        var invitation = await dbContext.InterviewInvitations
            .AsNoTracking()
            .FirstOrDefaultAsync(
                i => i.ApplicationId == app.Id && i.Status == InvitationStatus.ACTIVE,
                cancellationToken);

        if (invitation is null || invitation.BookingDeadlineUtc <= utcNow)
        {
            throw new BadRequestException("Interview booking window has expired or no active invitation exists.", "BOOKING_DEADLINE_EXPIRED");
        }

        var isRelational = dbContext.Database.IsRelational();
        if (!isRelational)
        {
            await InProcessLock.WaitAsync(cancellationToken);
        }

        await using var tx = isRelational
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            if (isRelational)
            {
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM interview_slots WHERE \"Id\" = {request.SlotId} FOR UPDATE",
                    cancellationToken);
            }

            var existingActive = await dbContext.InterviewBookings
                .Include(b => b.Slot)
                .FirstOrDefaultAsync(
                    b => b.ApplicationId == app.Id && b.Status == BookingStatus.ACTIVE,
                    cancellationToken);

            if (existingActive is not null)
            {
                if (!string.IsNullOrWhiteSpace(request.IdempotencyKey)
                    && existingActive.LastIdempotencyKey == request.IdempotencyKey.Trim()
                    && existingActive.SlotId == request.SlotId
                    && existingActive.Slot is not null)
                {
                    if (tx is not null)
                    {
                        await tx.CommitAsync(cancellationToken);
                    }
                    return MapToResponse(existingActive, existingActive.Slot);
                }

                throw new ConflictException(
                    "An active interview booking already exists for this application.",
                    "ACTIVE_BOOKING_ALREADY_EXISTS");
            }

            var slot = await dbContext.InterviewSlots
                .FirstOrDefaultAsync(s => s.Id == request.SlotId, cancellationToken)
                ?? throw new NotFoundException("Interview slot not found.", "SLOT_NOT_FOUND");

            if (slot.CampaignId != app.CampaignId)
            {
                throw new BadRequestException("Interview slot does not belong to this campaign.", "SLOT_CAMPAIGN_MISMATCH");
            }

            if (slot.Status != InterviewSlotStatus.OPEN || slot.StartAtUtc <= utcNow)
            {
                throw new ConflictException("Interview slot is not open for booking.", "SLOT_NOT_OPEN");
            }

            var activeCount = await dbContext.InterviewBookings
                .CountAsync(b => b.SlotId == slot.Id && b.Status == BookingStatus.ACTIVE, cancellationToken);

            if (activeCount >= slot.Capacity)
            {
                throw new ConflictException("Interview slot is full.", "SLOT_FULL");
            }

            var trimmedIdem = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
            var booking = new InterviewBooking
            {
                Id = Guid.NewGuid(),
                ApplicationId = app.Id,
                SlotId = slot.Id,
                Status = BookingStatus.ACTIVE,
                AttendanceStatus = AttendanceStatus.UNMARKED,
                BookedAtUtc = utcNow,
                LastIdempotencyKey = trimmedIdem
            };

            dbContext.InterviewBookings.Add(booking);
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException(
                    "An active interview booking already exists for this application.",
                    "ACTIVE_BOOKING_ALREADY_EXISTS");
            }

            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            if (emailService is not null)
            {
                try
                {
                    await emailService.SendBookingConfirmationAsync(
                        campaign.ClubId,
                        app.Id,
                        app.Email,
                        app.FullName,
                        campaign.Club?.Name ?? string.Empty,
                        campaign.Title,
                        slot.StartAtUtc,
                        slot.EndAtUtc,
                        slot.Mode.ToString(),
                        slot.LocationOrLink,
                        isRescheduled: false,
                        deduplicationKey: $"booking-created:{booking.Id}",
                        cancellationToken);
                }
                catch
                {
                    // Do not rollback booking on email failure
                }
            }

            if (calendarSyncService is not null)
            {
                await calendarSyncService.TrySyncSlotSafelyAsync(slot.Id, cancellationToken);
            }

            return MapToResponse(booking, slot);
        }
        finally
        {
            if (!isRelational)
            {
                InProcessLock.Release();
            }
        }
    }

    public async Task<BookingResponse> RescheduleSlotAsync(
        string rawToken,
        RescheduleBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await ApplicationTokenHelper.VerifyAndResolveTokenAsync(dbContext, rawToken, cancellationToken);
        var app = accessToken.Application!;
        var campaign = app.Campaign!;
        var utcNow = DateTime.UtcNow;

        var invitation = await dbContext.InterviewInvitations
            .AsNoTracking()
            .FirstOrDefaultAsync(
                i => i.ApplicationId == app.Id && i.Status == InvitationStatus.ACTIVE,
                cancellationToken);

        if (invitation is null || invitation.BookingDeadlineUtc <= utcNow)
        {
            throw new BadRequestException("Interview rescheduling deadline has passed.", "BOOKING_DEADLINE_EXPIRED");
        }

        var trimmedIdem = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();

        var isRelational = dbContext.Database.IsRelational();
        if (!isRelational)
        {
            await InProcessLock.WaitAsync(cancellationToken);
        }

        await using var tx = isRelational
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var booking = await dbContext.InterviewBookings
                .Include(b => b.Slot)
                .FirstOrDefaultAsync(
                    b => b.ApplicationId == app.Id && b.Status == BookingStatus.ACTIVE,
                    cancellationToken)
                ?? throw new NotFoundException("No active interview booking found to reschedule.", "ACTIVE_BOOKING_NOT_FOUND");

            // Idempotent replay check before mutating
            if (trimmedIdem is not null)
            {
                var alreadyProcessed = await dbContext.BookingHistories
                    .AsNoTracking()
                    .AnyAsync(h => h.BookingId == booking.Id && h.IdempotencyKey == trimmedIdem, cancellationToken);

                if (alreadyProcessed && booking.Slot is not null)
                {
                    if (tx is not null)
                    {
                        await tx.CommitAsync(cancellationToken);
                    }
                    return MapToResponse(booking, booking.Slot);
                }
            }

            if (booking.SlotId == request.NewSlotId)
            {
                throw new BadRequestException("New slot must be different from the current booked slot.", "SAME_SLOT_SELECTED");
            }

            var oldSlotId = booking.SlotId;
            if (isRelational)
            {
                var firstLock = oldSlotId.CompareTo(request.NewSlotId) <= 0 ? oldSlotId : request.NewSlotId;
                var secondLock = oldSlotId.CompareTo(request.NewSlotId) <= 0 ? request.NewSlotId : oldSlotId;
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM interview_slots WHERE \"Id\" = {firstLock} FOR UPDATE",
                    cancellationToken);
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM interview_slots WHERE \"Id\" = {secondLock} FOR UPDATE",
                    cancellationToken);
            }

            // Validate new slot FIRST before modifying booking!
            var newSlot = await dbContext.InterviewSlots
                .FirstOrDefaultAsync(s => s.Id == request.NewSlotId, cancellationToken)
                ?? throw new NotFoundException("Target interview slot not found.", "SLOT_NOT_FOUND");

            if (newSlot.CampaignId != app.CampaignId)
            {
                throw new BadRequestException("Target slot does not belong to this campaign.", "SLOT_CAMPAIGN_MISMATCH");
            }

            if (newSlot.Status != InterviewSlotStatus.OPEN || newSlot.StartAtUtc <= utcNow)
            {
                throw new ConflictException("Target interview slot is not open.", "SLOT_NOT_OPEN");
            }

            var newSlotActiveCount = await dbContext.InterviewBookings
                .CountAsync(b => b.SlotId == newSlot.Id && b.Status == BookingStatus.ACTIVE, cancellationToken);

            if (newSlotActiveCount >= newSlot.Capacity)
            {
                throw new ConflictException("Target interview slot is full.", "SLOT_FULL");
            }

            var history = new BookingHistory
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                ApplicationId = app.Id,
                OldSlotId = oldSlotId,
                NewSlotId = newSlot.Id,
                ChangedAtUtc = utcNow,
                ActorType = BookingActorType.APPLICANT,
                ActorUserId = null,
                Reason = request.Reason?.Trim(),
                IdempotencyKey = trimmedIdem
            };

            booking.SlotId = newSlot.Id;
            booking.LastRescheduledAtUtc = utcNow;
            booking.LastIdempotencyKey = trimmedIdem;

            dbContext.BookingHistories.Add(history);
            await dbContext.SaveChangesAsync(cancellationToken);

            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            if (emailService is not null)
            {
                try
                {
                    await emailService.SendBookingConfirmationAsync(
                        campaign.ClubId,
                        app.Id,
                        app.Email,
                        app.FullName,
                        campaign.Club?.Name ?? string.Empty,
                        campaign.Title,
                        newSlot.StartAtUtc,
                        newSlot.EndAtUtc,
                        newSlot.Mode.ToString(),
                        newSlot.LocationOrLink,
                        isRescheduled: true,
                        deduplicationKey: $"booking-rescheduled:{history.Id}",
                        cancellationToken);
                }
                catch
                {
                    // Do not rollback reschedule on email failure
                }
            }

            if (calendarSyncService is not null)
            {
                await calendarSyncService.TrySyncSlotSafelyAsync(oldSlotId, cancellationToken);
                await calendarSyncService.TrySyncSlotSafelyAsync(newSlot.Id, cancellationToken);
            }

            return MapToResponse(booking, newSlot);
        }
        finally
        {
            if (!isRelational)
            {
                InProcessLock.Release();
            }
        }
    }

    public async Task<BookingResponse> MarkAttendanceAsync(
        Guid bookingId,
        MarkAttendanceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.AttendanceStatus))
        {
            throw new BadRequestException("Invalid attendance status.", "INVALID_ATTENDANCE_STATUS");
        }

        var booking = await dbContext.InterviewBookings
            .Include(b => b.Slot)
                .ThenInclude(s => s!.Campaign)
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken)
            ?? throw new NotFoundException("Booking not found.", "BOOKING_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            booking.Slot!.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER, ClubRole.INTERVIEWER],
            cancellationToken);

        booking.AttendanceStatus = request.AttendanceStatus;
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponse(booking, booking.Slot);
    }

    public async Task<IReadOnlyList<BookingResponse>> GetSlotBookingsAsync(
        Guid slotId,
        CancellationToken cancellationToken = default)
    {
        var slot = await dbContext.InterviewSlots
            .AsNoTracking()
            .Include(s => s.Campaign)
            .FirstOrDefaultAsync(s => s.Id == slotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.", "SLOT_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            slot.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER, ClubRole.INTERVIEWER],
            cancellationToken);

        if (!actor.IsSystemAdmin)
        {
            var roles = await StaffPermissionGuard.GetActiveClubRolesAsync(dbContext, actor, slot.Campaign.ClubId, cancellationToken);
            if (!roles.Contains(ClubRole.CLUB_MANAGER) && !roles.Contains(ClubRole.RECRUITER))
            {
                var assignedToSlot = await dbContext.InterviewAssignments
                    .AsNoTracking()
                    .AnyAsync(a => a.SlotId == slotId && a.InterviewerUserId == actor.Id && a.IsActive, cancellationToken);
                if (!assignedToSlot)
                {
                    throw new ForbiddenException("Interviewer is not assigned to this slot.", "SLOT_NOT_ASSIGNED");
                }
            }
        }

        return await dbContext.InterviewBookings
            .AsNoTracking()
            .Where(b => b.SlotId == slotId && b.Status == BookingStatus.ACTIVE)
            .OrderBy(b => b.BookedAtUtc)
            .Select(b => new BookingResponse(
                b.Id,
                b.ApplicationId,
                b.SlotId,
                slot.StartAtUtc,
                slot.EndAtUtc,
                slot.Mode,
                slot.LocationOrLink,
                b.Status,
                b.AttendanceStatus,
                b.BookedAtUtc,
                b.LastRescheduledAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BookingHistoryResponse>> GetApplicationBookingHistoryAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        var application = await dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Campaign)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application not found.", "APPLICATION_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            application.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        return await dbContext.BookingHistories
            .AsNoTracking()
            .Where(h => h.ApplicationId == applicationId)
            .OrderByDescending(h => h.ChangedAtUtc)
            .Select(h => new BookingHistoryResponse(
                h.Id,
                h.BookingId,
                h.ApplicationId,
                h.OldSlotId,
                h.NewSlotId,
                h.ChangedAtUtc,
                h.ActorType,
                h.ActorUserId,
                h.Reason))
            .ToListAsync(cancellationToken);
    }

    private static BookingResponse MapToResponse(InterviewBooking b, InterviewSlot s) => new(
        b.Id,
        b.ApplicationId,
        b.SlotId,
        s.StartAtUtc,
        s.EndAtUtc,
        s.Mode,
        s.LocationOrLink,
        b.Status,
        b.AttendanceStatus,
        b.BookedAtUtc,
        b.LastRescheduledAtUtc);
}
