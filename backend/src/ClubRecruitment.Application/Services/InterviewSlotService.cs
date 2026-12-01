using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.InterviewSlots;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class InterviewSlotService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext,
    ICalendarSyncService? calendarSyncService = null) : IInterviewSlotService
{
    public async Task<InterviewSlotResponse> CreateSlotAsync(
        CreateInterviewSlotRequest request,
        CancellationToken cancellationToken = default)
    {
        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CampaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        ValidateSlotInput(request.StartAtUtc, request.EndAtUtc, request.Capacity, request.LocationOrLink, out var startUtc, out var endUtc);

        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            StartAtUtc = startUtc,
            EndAtUtc = endUtc,
            Mode = request.Mode,
            LocationOrLink = request.LocationOrLink.Trim(),
            Capacity = request.Capacity,
            Status = InterviewSlotStatus.OPEN,
            CreatedByUserId = actor.Id
        };

        dbContext.InterviewSlots.Add(slot);
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponse(slot, bookedCount: 0);
    }

    public async Task<InterviewSlotResponse> UpdateSlotAsync(
        Guid slotId,
        UpdateInterviewSlotRequest request,
        CancellationToken cancellationToken = default)
    {
        var slot = await dbContext.InterviewSlots
            .Include(s => s.Campaign)
            .FirstOrDefaultAsync(s => s.Id == slotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.", "SLOT_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            slot.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (slot.Status == InterviewSlotStatus.CANCELLED)
        {
            throw new ConflictException("Cancelled interview slot cannot be edited.", "SLOT_CANCELLED");
        }

        ValidateSlotInput(request.StartAtUtc, request.EndAtUtc, request.Capacity, request.LocationOrLink, out var startUtc, out var endUtc);

        slot.StartAtUtc = startUtc;
        slot.EndAtUtc = endUtc;
        slot.Mode = request.Mode;
        slot.LocationOrLink = request.LocationOrLink.Trim();
        slot.Capacity = request.Capacity;
        if (request.Status is InterviewSlotStatus.OPEN or InterviewSlotStatus.CLOSED)
        {
            slot.Status = request.Status;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (calendarSyncService is not null)
        {
            await calendarSyncService.TrySyncSlotSafelyAsync(slot.Id, cancellationToken);
        }
        return MapToResponse(slot, bookedCount: 0);
    }

    public async Task<InterviewSlotResponse> CancelSlotAsync(
        Guid slotId,
        CancellationToken cancellationToken = default)
    {
        var slot = await dbContext.InterviewSlots
            .Include(s => s.Campaign)
            .FirstOrDefaultAsync(s => s.Id == slotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.", "SLOT_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            slot.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (slot.Status != InterviewSlotStatus.CANCELLED)
        {
            slot.Status = InterviewSlotStatus.CANCELLED;
            slot.CancelledAtUtc = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            if (calendarSyncService is not null)
            {
                await calendarSyncService.TryCancelSlotEventSafelyAsync(slot.Id, cancellationToken);
            }
        }

        return MapToResponse(slot, bookedCount: 0);
    }

    public async Task<IReadOnlyList<InterviewSlotResponse>> GetCampaignSlotsAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER, ClubRole.INTERVIEWER],
            cancellationToken);

        var slots = await dbContext.InterviewSlots
            .AsNoTracking()
            .Where(s => s.CampaignId == campaignId)
            .OrderBy(s => s.StartAtUtc)
            .ToListAsync(cancellationToken);

        var slotIds = slots.Select(s => s.Id).ToList();
        var counts = await dbContext.InterviewBookings
            .AsNoTracking()
            .Where(b => slotIds.Contains(b.SlotId) && b.Status == BookingStatus.ACTIVE)
            .GroupBy(b => b.SlotId)
            .Select(g => new { SlotId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SlotId, x => x.Count, cancellationToken);

        return slots
            .Select(s => MapToResponse(s, counts.GetValueOrDefault(s.Id, 0)))
            .ToList();
    }

    public async Task<IReadOnlyList<AvailableSlotForApplicantResponse>> GetAvailableSlotsByTokenAsync(
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await ApplicationTokenHelper.VerifyAndResolveTokenAsync(dbContext, rawToken, cancellationToken);
        var app = accessToken.Application!;
        var utcNow = DateTime.UtcNow;

        var invitation = await dbContext.InterviewInvitations
            .AsNoTracking()
            .FirstOrDefaultAsync(
                i => i.ApplicationId == app.Id
                    && i.Status == InvitationStatus.ACTIVE
                    && i.BookingDeadlineUtc > utcNow,
                cancellationToken);

        if (invitation is null)
        {
            throw new ForbiddenException("Applicant is not eligible to view or book interview slots.", "NOT_ELIGIBLE_FOR_BOOKING");
        }

        var openSlots = await dbContext.InterviewSlots
            .AsNoTracking()
            .Where(s => s.CampaignId == app.CampaignId
                && s.Status == InterviewSlotStatus.OPEN
                && s.StartAtUtc > utcNow)
            .OrderBy(s => s.StartAtUtc)
            .ToListAsync(cancellationToken);

        var openSlotIds = openSlots.Select(s => s.Id).ToList();
        var counts = await dbContext.InterviewBookings
            .AsNoTracking()
            .Where(b => openSlotIds.Contains(b.SlotId) && b.Status == BookingStatus.ACTIVE)
            .GroupBy(b => b.SlotId)
            .Select(g => new { SlotId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SlotId, x => x.Count, cancellationToken);

        return openSlots
            .Select(s =>
            {
                var remaining = s.Capacity - counts.GetValueOrDefault(s.Id, 0);
                return new AvailableSlotForApplicantResponse(
                    s.Id,
                    s.StartAtUtc,
                    s.EndAtUtc,
                    s.Mode,
                    s.LocationOrLink,
                    remaining);
            })
            .Where(s => s.RemainingCapacity > 0)
            .ToList();
    }

    private static void ValidateSlotInput(
        DateTime startAt,
        DateTime endAt,
        int capacity,
        string locationOrLink,
        out DateTime startUtc,
        out DateTime endUtc)
    {
        startUtc = TimeZoneHelper.EnsureUtc(startAt);
        endUtc = TimeZoneHelper.EnsureUtc(endAt);

        if (startUtc >= endUtc)
        {
            throw new BadRequestException("Slot StartAtUtc must be earlier than EndAtUtc.", "INVALID_SLOT_WINDOW");
        }

        if (capacity <= 0)
        {
            throw new BadRequestException("Slot capacity must be greater than 0.", "INVALID_SLOT_CAPACITY");
        }

        if (string.IsNullOrWhiteSpace(locationOrLink))
        {
            throw new BadRequestException("LocationOrLink is required.", "SLOT_LOCATION_REQUIRED");
        }
    }

    private static InterviewSlotResponse MapToResponse(InterviewSlot s, int bookedCount) => new(
        s.Id,
        s.CampaignId,
        s.StartAtUtc,
        s.EndAtUtc,
        s.Mode,
        s.LocationOrLink,
        s.Capacity,
        bookedCount,
        Math.Max(0, s.Capacity - bookedCount),
        s.Status,
        s.CancelledAtUtc);
}
