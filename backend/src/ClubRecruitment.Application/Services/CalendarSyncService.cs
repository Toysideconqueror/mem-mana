using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Calendar;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class CalendarSyncService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext,
    IGoogleCalendarClient googleCalendarClient) : ICalendarSyncService
{
    public async Task<ClubCalendarConfigResponse> UpsertClubCalendarConfigAsync(
        Guid clubId,
        UpsertClubCalendarConfigRequest request,
        CancellationToken cancellationToken = default)
    {
        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            clubId,
            [ClubRole.CLUB_MANAGER],
            cancellationToken);

        if (string.IsNullOrWhiteSpace(request.GoogleCalendarId))
        {
            throw new BadRequestException("GoogleCalendarId is required.", "CALENDAR_ID_REQUIRED");
        }

        var existing = await dbContext.ClubCalendarConfigs
            .FirstOrDefaultAsync(c => c.ClubId == clubId, cancellationToken);

        if (existing is null)
        {
            existing = new ClubCalendarConfig
            {
                Id = Guid.NewGuid(),
                ClubId = clubId,
                GoogleCalendarId = request.GoogleCalendarId.Trim(),
                SyncEnabled = request.SyncEnabled,
                AutoCreateGoogleMeet = request.AutoCreateGoogleMeet,
                ManualDefaultMeetingLink = request.ManualDefaultMeetingLink?.Trim()
            };
            dbContext.ClubCalendarConfigs.Add(existing);
        }
        else
        {
            existing.GoogleCalendarId = request.GoogleCalendarId.Trim();
            existing.SyncEnabled = request.SyncEnabled;
            existing.AutoCreateGoogleMeet = request.AutoCreateGoogleMeet;
            existing.ManualDefaultMeetingLink = request.ManualDefaultMeetingLink?.Trim();
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClubCalendarConfigResponse(
            existing.Id,
            existing.ClubId,
            existing.GoogleCalendarId,
            existing.SyncEnabled,
            existing.AutoCreateGoogleMeet,
            existing.ManualDefaultMeetingLink);
    }

    public async Task<ClubCalendarConfigResponse?> GetClubCalendarConfigAsync(
        Guid clubId,
        CancellationToken cancellationToken = default)
    {
        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            clubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var cfg = await dbContext.ClubCalendarConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClubId == clubId, cancellationToken);

        return cfg is null
            ? null
            : new ClubCalendarConfigResponse(
                cfg.Id,
                cfg.ClubId,
                cfg.GoogleCalendarId,
                cfg.SyncEnabled,
                cfg.AutoCreateGoogleMeet,
                cfg.ManualDefaultMeetingLink);
    }

    public async Task<CalendarSyncEventResponse> SyncSlotAsync(
        Guid slotId,
        CancellationToken cancellationToken = default)
    {
        var slot = await dbContext.InterviewSlots
            .AsNoTracking()
            .Include(s => s.Campaign)
            .FirstOrDefaultAsync(s => s.Id == slotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.", "SLOT_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            slot.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var synced = await SyncSlotInternalAsync(slotId, requireConfig: true, cancellationToken);
        return MapEventResponse(synced!);
    }

    public async Task<CalendarSyncEventResponse> RetrySyncEventAsync(
        Guid syncEventId,
        CancellationToken cancellationToken = default)
    {
        var ev = await dbContext.CalendarSyncEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == syncEventId, cancellationToken)
            ?? throw new NotFoundException("Calendar sync event not found.", "CALENDAR_EVENT_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            ev.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var synced = await SyncSlotInternalAsync(ev.SlotId, requireConfig: true, cancellationToken);
        return MapEventResponse(synced!);
    }

    public async Task<IReadOnlyList<CalendarSyncEventResponse>> GetClubSyncEventsAsync(
        Guid clubId,
        CancellationToken cancellationToken = default)
    {
        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            clubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        return await dbContext.CalendarSyncEvents
            .AsNoTracking()
            .Where(e => e.ClubId == clubId)
            .OrderByDescending(e => e.UpdatedAtUtc ?? e.CreatedAtUtc)
            .Select(e => new CalendarSyncEventResponse(
                e.Id,
                e.ClubId,
                e.SlotId,
                e.ExternalEventId,
                e.MeetLink,
                e.Status,
                e.RetryCount,
                e.LastSyncedAtUtc,
                e.LastError))
            .ToListAsync(cancellationToken);
    }

    public async Task TrySyncSlotSafelyAsync(Guid slotId, CancellationToken cancellationToken = default)
    {
        try
        {
            await SyncSlotInternalAsync(slotId, requireConfig: false, cancellationToken);
        }
        catch
        {
            // Never let Google Calendar errors affect committed booking/slot operations
        }
    }

    public async Task TryCancelSlotEventSafelyAsync(Guid slotId, CancellationToken cancellationToken = default)
    {
        try
        {
            var syncEvent = await dbContext.CalendarSyncEvents
                .FirstOrDefaultAsync(e => e.SlotId == slotId, cancellationToken);

            if (syncEvent is null)
            {
                return;
            }

            var config = await dbContext.ClubCalendarConfigs
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ClubId == syncEvent.ClubId && c.SyncEnabled, cancellationToken);

            if (config is not null && !string.IsNullOrWhiteSpace(syncEvent.ExternalEventId))
            {
                var outcome = await googleCalendarClient.CancelSlotEventAsync(
                    config.GoogleCalendarId,
                    syncEvent.ExternalEventId,
                    cancellationToken);

                if (outcome.Succeeded)
                {
                    syncEvent.Status = CalendarSyncStatus.CANCELLED;
                    syncEvent.LastSyncedAtUtc = DateTime.UtcNow;
                    syncEvent.LastError = null;
                }
                else
                {
                    syncEvent.Status = CalendarSyncStatus.FAILED;
                    syncEvent.LastError = outcome.ErrorMessage;
                }
            }
            else
            {
                syncEvent.Status = CalendarSyncStatus.CANCELLED;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Never fail slot cancellation on Google Calendar error
        }
    }

    private async Task<CalendarSyncEvent?> SyncSlotInternalAsync(
        Guid slotId,
        bool requireConfig,
        CancellationToken cancellationToken)
    {
        var slot = await dbContext.InterviewSlots
            .Include(s => s.Campaign)
                .ThenInclude(c => c!.Club)
            .FirstOrDefaultAsync(s => s.Id == slotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.", "SLOT_NOT_FOUND");

        var clubId = slot.Campaign!.ClubId;
        var config = await dbContext.ClubCalendarConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClubId == clubId && c.SyncEnabled, cancellationToken);

        if (config is null)
        {
            if (requireConfig)
            {
                throw new BadRequestException("Club Google Calendar integration is not enabled or configured.", "CALENDAR_CONFIG_MISSING");
            }
            return null;
        }

        var deduplicationKey = $"slot-calendar:{slot.Id}";
        var syncEvent = await dbContext.CalendarSyncEvents
            .FirstOrDefaultAsync(e => e.SlotId == slot.Id || e.DeduplicationKey == deduplicationKey, cancellationToken);

        if (syncEvent is null)
        {
            syncEvent = new CalendarSyncEvent
            {
                Id = Guid.NewGuid(),
                ClubId = clubId,
                SlotId = slot.Id,
                DeduplicationKey = deduplicationKey,
                Status = CalendarSyncStatus.PENDING
            };
            dbContext.CalendarSyncEvents.Add(syncEvent);
        }

        var applicantEmails = await dbContext.InterviewBookings
            .AsNoTracking()
            .Where(b => b.SlotId == slot.Id && b.Status == BookingStatus.ACTIVE && b.Application != null)
            .Select(b => b.Application!.Email)
            .ToListAsync(cancellationToken);

        var interviewerEmails = await dbContext.InterviewAssignments
            .AsNoTracking()
            .Where(a => a.SlotId == slot.Id && a.IsActive && a.Interviewer != null && a.Interviewer.Email != null)
            .Select(a => a.Interviewer!.Email!)
            .ToListAsync(cancellationToken);

        var attendees = applicantEmails.Concat(interviewerEmails).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var fallbackLink = string.IsNullOrWhiteSpace(slot.LocationOrLink)
            ? config.ManualDefaultMeetingLink ?? string.Empty
            : slot.LocationOrLink;

        var autoCreateMeet = slot.Mode == InterviewMode.ONLINE && config.AutoCreateGoogleMeet;

        var outcome = await googleCalendarClient.UpsertSlotEventAsync(
            config.GoogleCalendarId,
            syncEvent.ExternalEventId,
            summary: $"[{slot.Campaign.Club?.Name}] Interview - {slot.Campaign.Title}",
            description: $"Interview slot for {slot.Campaign.Title}",
            slot.StartAtUtc,
            slot.EndAtUtc,
            autoCreateMeet,
            fallbackLink,
            attendees,
            deduplicationKey,
            cancellationToken);

        syncEvent.RetryCount++;
        if (outcome.Succeeded)
        {
            syncEvent.Status = CalendarSyncStatus.SUCCESS;
            syncEvent.ExternalEventId = outcome.ExternalEventId;
            syncEvent.MeetLink = string.IsNullOrWhiteSpace(outcome.MeetLink) ? fallbackLink : outcome.MeetLink;
            syncEvent.LastSyncedAtUtc = DateTime.UtcNow;
            syncEvent.LastError = null;

            if (slot.Mode == InterviewMode.ONLINE && !string.IsNullOrWhiteSpace(syncEvent.MeetLink))
            {
                slot.LocationOrLink = syncEvent.MeetLink;
            }
        }
        else
        {
            syncEvent.Status = CalendarSyncStatus.FAILED;
            syncEvent.LastError = outcome.ErrorMessage;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return syncEvent;
    }

    private static CalendarSyncEventResponse MapEventResponse(CalendarSyncEvent e) => new(
        e.Id,
        e.ClubId,
        e.SlotId,
        e.ExternalEventId,
        e.MeetLink,
        e.Status,
        e.RetryCount,
        e.LastSyncedAtUtc,
        e.LastError);
}
