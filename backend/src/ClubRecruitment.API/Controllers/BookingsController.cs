using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize(Roles = "Applicant")]
[Route("api/bookings")]
public sealed class BookingsController : ControllerBase
{
    private readonly IBookingService _service;

    public BookingsController(IBookingService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    /// <summary>Books a seat; 409 when the slot is full ("Ca phỏng vấn đã hết chỗ."), the round is locked, or times overlap.</summary>
    [HttpPost]
    public async Task<ActionResult<BookingDto>> Book(
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var booking = await _service.BookAsync(request, cancellationToken);
        return Created($"/api/bookings/{booking.Id}", booking);
    }

    /// <summary>Moves an active booking to another slot of the same round, releasing the old seat atomically.</summary>
    [HttpPut("{bookingId:guid}/reschedule")]
    public async Task<ActionResult<BookingDto>> Reschedule(
        Guid bookingId,
        [FromBody] RescheduleBookingRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.RescheduleAsync(bookingId, request, cancellationToken));

    /// <summary>Cancels an active booking, frees the seat and rolls the application status back.</summary>
    [HttpDelete("{bookingId:guid}")]
    public async Task<IActionResult> Cancel(Guid bookingId, CancellationToken cancellationToken)
    {
        await _service.CancelAsync(bookingId, cancellationToken);
        return NoContent();
    }

    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> ListMine(CancellationToken cancellationToken) =>
        Ok(await _service.ListMineAsync(cancellationToken));
}
