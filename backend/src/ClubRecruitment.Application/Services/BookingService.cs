using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class BookingService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IBookingService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public Task<BookingDto> BookAsync(CreateBookingRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 5).");

    public Task<BookingDto> RescheduleAsync(Guid bookingId, RescheduleBookingRequest request, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 5).");

    public Task CancelAsync(Guid bookingId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 5).");

    public Task<IReadOnlyList<BookingDto>> ListMineAsync(CancellationToken cancellationToken = default) =>
        throw new NotImplementedException("Assigned to An (Task 5).");
}
