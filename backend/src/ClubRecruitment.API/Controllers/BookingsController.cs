using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/bookings")]
public sealed class BookingsController : ControllerBase
{
    public BookingsController(IBookingService service)
    {
        ArgumentNullException.ThrowIfNull(service);
    }
}
