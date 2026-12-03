using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/public/clubs")]
public sealed class ClubsController(ClubService clubService) : ControllerBase
{
    [HttpGet]
    public Task<List<PublicClubResponse>> List(CancellationToken cancellationToken) =>
        clubService.ListPublicAsync(cancellationToken);

    [HttpGet("{slug}")]
    public Task<PublicClubResponse> Get(string slug, CancellationToken cancellationToken) =>
        clubService.GetPublicAsync(slug, cancellationToken);
}
