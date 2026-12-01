using ClubRecruitment.Application.DTOs.Bookings;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IBookingService
{
    Task<BookingResponse> BookSlotAsync(
        string rawToken,
        CreateBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingResponse> RescheduleSlotAsync(
        string rawToken,
        RescheduleBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingResponse> MarkAttendanceAsync(
        Guid bookingId,
        MarkAttendanceRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingResponse>> GetSlotBookingsAsync(
        Guid slotId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingHistoryResponse>> GetApplicationBookingHistoryAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default);
}
