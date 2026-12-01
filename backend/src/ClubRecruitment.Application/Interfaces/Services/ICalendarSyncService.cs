using ClubRecruitment.Application.DTOs.Calendar;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface ICalendarSyncService
{
    Task<ClubCalendarConfigResponse> UpsertClubCalendarConfigAsync(
        Guid clubId,
        UpsertClubCalendarConfigRequest request,
        CancellationToken cancellationToken = default);

    Task<ClubCalendarConfigResponse?> GetClubCalendarConfigAsync(
        Guid clubId,
        CancellationToken cancellationToken = default);

    Task<CalendarSyncEventResponse> SyncSlotAsync(
        Guid slotId,
        CancellationToken cancellationToken = default);

    Task<CalendarSyncEventResponse> RetrySyncEventAsync(
        Guid syncEventId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CalendarSyncEventResponse>> GetClubSyncEventsAsync(
        Guid clubId,
        CancellationToken cancellationToken = default);

    Task TrySyncSlotSafelyAsync(Guid slotId, CancellationToken cancellationToken = default);
    Task TryCancelSlotEventSafelyAsync(Guid slotId, CancellationToken cancellationToken = default);
}
