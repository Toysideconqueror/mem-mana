using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/bookings")]
public sealed class BookingsController(IBookingService bookingService) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<BookingResponse>> BookSlot(
        [FromHeader(Name = "X-Application-Token")] string token,
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.BookSlotAsync(token, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("reschedule")]
    [AllowAnonymous]
    public async Task<ActionResult<BookingResponse>> RescheduleSlot(
        [FromHeader(Name = "X-Application-Token")] string token,
        [FromBody] RescheduleBookingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.RescheduleSlotAsync(token, request, cancellationToken);
        return Ok(result);
    }

    [HttpPut("{bookingId:guid}/attendance")]
    [Authorize]
    public async Task<ActionResult<BookingResponse>> MarkAttendance(
        Guid bookingId,
        [FromBody] MarkAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.MarkAttendanceAsync(bookingId, request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("slots/{slotId:guid}")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<BookingResponse>>> GetSlotBookings(
        Guid slotId,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.GetSlotBookingsAsync(slotId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("applications/{applicationId:guid}/history")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<BookingHistoryResponse>>> GetApplicationBookingHistory(
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.GetApplicationBookingHistoryAsync(applicationId, cancellationToken);
        return Ok(result);
    }
}
