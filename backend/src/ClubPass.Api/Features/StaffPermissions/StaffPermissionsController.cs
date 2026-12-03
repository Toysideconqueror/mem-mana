using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubPass.Api.Features.StaffPermissions;

[ApiController]
[Authorize]
public sealed class StaffPermissionsController(StaffPermissionService permissions) : ControllerBase
{
    [HttpPost("api/admin/clubs/{clubId:guid}/managers")]
    [ProducesResponseType<StaffPermissionResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> GrantManager(Guid clubId, GrantManagerRequest request) =>
        StatusCode(StatusCodes.Status201Created, await permissions.GrantManagerAsync(clubId, request));

    [HttpGet("api/clubs/{clubId:guid}/staff")]
    public Task<List<StaffPermissionResponse>> ListStaff(Guid clubId, [FromQuery] PermissionStatus? status) =>
        permissions.ListAsync(clubId, status);

    [HttpPost("api/clubs/{clubId:guid}/staff")]
    [ProducesResponseType<StaffPermissionResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> GrantStaff(Guid clubId, GrantStaffRequest request) =>
        StatusCode(StatusCodes.Status201Created, await permissions.GrantStaffAsync(clubId, request));

    [HttpPost("api/staff-permissions/{permissionId:guid}/revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke(Guid permissionId)
    {
        await permissions.RevokeAsync(permissionId);
        return NoContent();
    }
}
