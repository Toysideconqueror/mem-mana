using ClubRecruitment.Application.DTOs.AccessControl;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/access-control")]
public sealed class AccessControlController : ControllerBase
{
    private readonly IAccessControlService _service;

    public AccessControlController(IAccessControlService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<UserAdminDto>>> ListUsers(
        CancellationToken cancellationToken) =>
        Ok(await _service.ListUsersAsync(cancellationToken));

    [HttpPut("users/{userId:guid}/role")]
    public async Task<ActionResult<UserAdminDto>> AssignRole(
        Guid userId,
        [FromBody] AssignUserRoleRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _service.AssignRoleAsync(userId, request, cancellationToken));
}
