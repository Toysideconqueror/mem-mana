using ClubRecruitment.Application.DTOs.Clubs;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/clubs")]
public sealed class ClubsController : ControllerBase
{
    private readonly IClubService _service;

    public ClubsController(IClubService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ClubDto>>> List(CancellationToken cancellationToken) =>
        Ok(await _service.ListAsync(cancellationToken));

    [HttpGet("{clubId:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<ClubDto>> GetById(Guid clubId, CancellationToken cancellationToken) =>
        Ok(await _service.GetByIdAsync(clubId, cancellationToken));

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ClubDto>> Create(
        [FromBody] CreateClubRequest request,
        CancellationToken cancellationToken)
    {
        var club = await _service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { clubId = club.Id }, club);
    }

    [HttpPut("{clubId:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ClubDto>> Update(
        Guid clubId,
        [FromBody] UpdateClubRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.UpdateAsync(clubId, request, cancellationToken));
}
