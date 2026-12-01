using ClubRecruitment.Application.DTOs.Calendar;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/calendar")]
[Authorize]
public sealed class CalendarController(ICalendarSyncService calendarSyncService) : ControllerBase
{
    [HttpPut("clubs/{clubId:guid}/config")]
    public async Task<ActionResult<ClubCalendarConfigResponse>> UpsertConfig(
        Guid clubId,
        [FromBody] UpsertClubCalendarConfigRequest request,
        CancellationToken cancellationToken)
    {
        var result = await calendarSyncService.UpsertClubCalendarConfigAsync(clubId, request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("clubs/{clubId:guid}/config")]
    public async Task<ActionResult<ClubCalendarConfigResponse>> GetConfig(
        Guid clubId,
        CancellationToken cancellationToken)
    {
        var result = await calendarSyncService.GetClubCalendarConfigAsync(clubId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("slots/{slotId:guid}/sync")]
    public async Task<ActionResult<CalendarSyncEventResponse>> SyncSlot(
        Guid slotId,
        CancellationToken cancellationToken)
    {
        var result = await calendarSyncService.SyncSlotAsync(slotId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("events/{syncEventId:guid}/retry")]
    public async Task<ActionResult<CalendarSyncEventResponse>> RetryEvent(
        Guid syncEventId,
        CancellationToken cancellationToken)
    {
        var result = await calendarSyncService.RetrySyncEventAsync(syncEventId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("clubs/{clubId:guid}/events")]
    public async Task<ActionResult<IReadOnlyList<CalendarSyncEventResponse>>> GetClubEvents(
        Guid clubId,
        CancellationToken cancellationToken)
    {
        var result = await calendarSyncService.GetClubSyncEventsAsync(clubId, cancellationToken);
        return Ok(result);
    }
}
