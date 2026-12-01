using ClubRecruitment.Application.DTOs.AccessControl;
using ClubRecruitment.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubRecruitment.API.Controllers;

[ApiController]
[Route("api/access-control")]
[Authorize]
public sealed class AccessControlController(IAccessControlService accessControlService) : ControllerBase
{
    [HttpPost("permissions")]
    public async Task<ActionResult<ClubPermissionResponse>> GrantPermission(
        [FromBody] GrantClubPermissionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await accessControlService.GrantClubPermissionAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("permissions/{permissionId:guid}/revoke")]
    public async Task<ActionResult<ClubPermissionResponse>> RevokePermission(
        Guid permissionId,
        CancellationToken cancellationToken)
    {
        var result = await accessControlService.RevokeClubPermissionAsync(permissionId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("clubs/{clubId:guid}/permissions")]
    public async Task<ActionResult<IReadOnlyList<ClubPermissionResponse>>> GetClubPermissions(
        Guid clubId,
        CancellationToken cancellationToken)
    {
        var result = await accessControlService.GetClubPermissionsAsync(clubId, cancellationToken);
        return Ok(result);
    }
}
