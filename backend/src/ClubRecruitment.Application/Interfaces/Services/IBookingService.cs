using ClubRecruitment.Application.DTOs.Bookings;

namespace ClubRecruitment.Application.Interfaces.Services;

public interface IBookingService
{
    Task<BookingDto> BookAsync(CreateBookingRequest request, CancellationToken cancellationToken = default);
    Task<BookingDto> RescheduleAsync(Guid bookingId, RescheduleBookingRequest request, CancellationToken cancellationToken = default);
    Task CancelAsync(Guid bookingId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BookingDto>> ListMineAsync(CancellationToken cancellationToken = default);
}
