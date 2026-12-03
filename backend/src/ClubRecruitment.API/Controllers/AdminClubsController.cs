using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize]
[Route("api/admin/clubs")]
public sealed class AdminClubsController(ClubService clubService) : ControllerBase
{
    /// <summary>SYSTEM_ADMIN creates a club; then grants its CLUB_MANAGER with POST /api/admin/clubs/{clubId}/managers.</summary>
    [HttpPost]
    [ProducesResponseType<PublicClubResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateClubRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await clubService.CreateAsync(request, cancellationToken));
}
