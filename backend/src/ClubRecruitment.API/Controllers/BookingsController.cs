using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

/// <summary>T14/T15 for applicants: no login, only the X-Access-Token header from the status link.</summary>
[ApiController]
[Route("api/public/my-application")]
public sealed class MyBookingController(BookingService bookings) : ControllerBase
{
    [HttpGet("slots")]
    public Task<MySlotsResponse> Slots([FromHeader(Name = MyApplicationController.AccessTokenHeader)] string? accessToken,
        CancellationToken cancellationToken) =>
        bookings.ListSlotsAsync(accessToken, cancellationToken);

    [HttpPost("booking")]
    public Task<MyBookingResponse> Book([FromHeader(Name = MyApplicationController.AccessTokenHeader)] string? accessToken,
        BookSlotRequest request, CancellationToken cancellationToken) =>
        bookings.BookAsync(accessToken, request, cancellationToken);

    [HttpPost("booking/change")]
    public Task<MyBookingResponse> Change([FromHeader(Name = MyApplicationController.AccessTokenHeader)] string? accessToken,
        ChangeSlotRequest request, CancellationToken cancellationToken) =>
        bookings.ChangeAsync(accessToken, request, cancellationToken);
}

/// <summary>T15 staff side.</summary>
[ApiController]
[Authorize]
public sealed class BookingHistoryController(BookingService bookings) : ControllerBase
{
    [HttpGet("api/applications/{applicationId:guid}/booking-history")]
    public Task<List<BookingHistoryResponse>> History(Guid applicationId) => bookings.GetHistoryAsync(applicationId);
}
