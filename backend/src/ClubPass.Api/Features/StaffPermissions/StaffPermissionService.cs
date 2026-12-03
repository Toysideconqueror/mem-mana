using ClubPass.Api.Common;
using ClubPass.Api.Features.Clubs;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClubPass.Api.Features.StaffPermissions;

/// <summary>
/// T4: SYSTEM_ADMIN grants CLUB_MANAGER; a CLUB_MANAGER (or SYSTEM_ADMIN) grants and revokes RECRUITER and
/// INTERVIEWER in their club. Who the caller is comes from the JWT; what they may do is read from the database.
/// </summary>
public sealed class StaffPermissionService(AppDbContext db, ClubAccessService access, TimeProvider timeProvider)
{
    public const string PermissionNotFound = "PERMISSION_NOT_FOUND";
    public const string PermissionAlreadyGranted = "PERMISSION_ALREADY_GRANTED";
    public const int MaxEmailLength = 320;

    public async Task<StaffPermissionResponse> GrantManagerAsync(Guid clubId, GrantManagerRequest request)
    {
        var grantedBy = access.RequireSystemAdmin();
        return await GrantAsync(clubId, NormalizeEmail(request.Email), StaffRole.ClubManager, grantedBy);
    }

    public async Task<StaffPermissionResponse> GrantStaffAsync(Guid clubId, GrantStaffRequest request)
    {
        var grantedBy = await access.RequireClubRoleAsync(clubId, StaffRole.ClubManager);
        var role = request.Role switch
        {
            "RECRUITER" => StaffRole.Recruiter,
            "INTERVIEWER" => StaffRole.Interviewer,
            _ => throw ValidationError("role", "Vai trò phải là RECRUITER hoặc INTERVIEWER.")
        };
        return await GrantAsync(clubId, NormalizeEmail(request.Email), role, grantedBy);
    }

    /// <summary>The club's staff, history included: ACTIVE first, then newest grant first.</summary>
    public async Task<List<StaffPermissionResponse>> ListAsync(Guid clubId, PermissionStatus? status)
    {
        await access.RequireClubRoleAsync(clubId, StaffRole.ClubManager);
        await EnsureClubExistsAsync(clubId);

        var query = db.ClubUserPermissions.AsNoTracking().Where(permission => permission.ClubId == clubId);
        if (status is not null)
        {
            query = query.Where(permission => permission.Status == status);
        }

        return await query
            .OrderBy(permission => permission.Status)
            .ThenByDescending(permission => permission.GrantedAt)
            .ThenBy(permission => permission.Id)
            .Select(permission => StaffPermissionResponse.From(permission))
            .ToListAsync();
    }

    /// <summary>
    /// Revokes an ACTIVE grant; already revoked is a success (nothing changes). Revoking a CLUB_MANAGER
    /// needs SYSTEM_ADMIN. The conditional update makes parallel revokes record only the first one.
    /// </summary>
    public async Task RevokeAsync(Guid permissionId)
    {
        var target = await db.ClubUserPermissions.AsNoTracking()
                         .Where(permission => permission.Id == permissionId)
                         .Select(permission => new { permission.ClubId, permission.Role })
                         .FirstOrDefaultAsync()
                     ?? throw ApiException.NotFound(PermissionNotFound, "Không tìm thấy quyền nhân sự.");

        var revokedBy = target.Role == StaffRole.ClubManager
            ? access.RequireSystemAdmin()
            : await access.RequireClubRoleAsync(target.ClubId, StaffRole.ClubManager);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        await db.ClubUserPermissions
            .Where(permission => permission.Id == permissionId && permission.Status == PermissionStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(permission => permission.Status, PermissionStatus.Revoked)
                .SetProperty(permission => permission.RevokedBy, revokedBy)
                .SetProperty(permission => permission.RevokedAt, now));
    }

    /// <summary>
    /// Printable ASCII with exactly one '@', checked before lowercasing (a Kelvin sign would lowercase to 'k'),
    /// then the same normalization as the JWT email claim, so a grant always matches the person who signs in.
    /// </summary>
    internal static string NormalizeEmail(string? email)
    {
        var trimmed = email?.Trim() ?? string.Empty;
        var at = trimmed.IndexOf('@');
        var valid = trimmed.Length is > 0 and <= MaxEmailLength
                    && trimmed.All(c => c is >= '!' and <= '~')
                    && at > 0
                    && at == trimmed.LastIndexOf('@')
                    && at < trimmed.Length - 1;

        return valid ? EmailAddress.Normalize(trimmed) : throw ValidationError("email", "Email không hợp lệ.");
    }

    private async Task<StaffPermissionResponse> GrantAsync(Guid clubId, string email, StaffRole role, string grantedBy)
    {
        await EnsureClubExistsAsync(clubId);
        var permission = new ClubUserPermission
        {
            Id = Guid.CreateVersion7(),
            ClubId = clubId,
            Email = email,
            Role = role,
            Status = PermissionStatus.Active,
            GrantedBy = grantedBy,
            GrantedAt = timeProvider.GetUtcNow().UtcDateTime
        };
        db.ClubUserPermissions.Add(permission);

        try
        {
            await db.SaveChangesAsync();
        }
        // The partial unique index is the only duplicate check, so parallel grants cannot both get in.
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: "UX_ClubUserPermissions_ActiveGrant"
                                           })
        {
            throw AlreadyGranted();
        }

        return StaffPermissionResponse.From(permission);
    }

    private async Task EnsureClubExistsAsync(Guid clubId)
    {
        if (!await db.Clubs.AnyAsync(club => club.Id == clubId))
        {
            throw ApiException.NotFound(ClubService.ClubNotFound, "Không tìm thấy câu lạc bộ.");
        }
    }

    private static ApiException AlreadyGranted() =>
        ApiException.Conflict(PermissionAlreadyGranted, "Email này đã có vai trò này trong câu lạc bộ.");

    private static ApiException ValidationError(string field, string message) =>
        ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.",
            new Dictionary<string, string[]> { [field] = [message] });
}
