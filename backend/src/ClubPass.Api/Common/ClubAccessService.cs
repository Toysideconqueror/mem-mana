using System.Security.Claims;
using ClubPass.Api.Features.Staff;
using ClubPass.Api.Features.StaffPermissions;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubPass.Api.Common;

/// <summary>
/// The one place that decides what the signed-in staff member may do. Never trust a role, email or
/// clubId sent by the frontend: the JWT only says who the caller is, and rights are read again on
/// every request (SYSTEM_ADMIN from configuration; club roles from ClubUserPermission, added in T4),
/// so revoking a permission takes effect on the next request.
/// </summary>
public sealed class ClubAccessService(IHttpContextAccessor httpContextAccessor, IConfiguration configuration, AppDbContext db)
{
    public const string SystemAdminForbidden = "SYSTEM_ADMIN_REQUIRED";
    public const string ClubPermissionRequired = "CLUB_PERMISSION_REQUIRED";
    public const string PermissionRevoked = "PERMISSION_REVOKED";

    private readonly HashSet<string> _systemAdmins = (configuration["Auth:SystemAdminEmails"] ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(EmailAddress.Normalize)
        .Concat(StaffAccountSeeder.IsEnabled(configuration) ? [StaffAccountSeeder.AdminEmail] : [])
        .ToHashSet();

    /// <summary>Normalized email of the signed-in staff member; 401 when not signed in.</summary>
    public string GetCurrentEmail()
    {
        var email = httpContextAccessor.HttpContext?.User.FindFirstValue(JwtClaims.Email);
        return string.IsNullOrWhiteSpace(email) ? throw ApiException.Unauthorized() : EmailAddress.Normalize(email);
    }

    public bool IsSystemAdmin(string email) => _systemAdmins.Contains(EmailAddress.Normalize(email));

    /// <summary>
    /// May this Gmail enter the staff area at all? Checked before any staff account or JWT is issued (T5).
    /// SYSTEM_ADMIN, or at least one ACTIVE ClubUserPermission in any club. Read from the database on every
    /// sign-in: a Gmail whose last permission was revoked is refused at its next sign-in (Revoked, so the
    /// message can say so; None = never granted).
    /// </summary>
    /// <param name="email">Already normalized (<see cref="EmailAddress.Normalize"/>), as stored in grants.</param>
    public async Task<StaffAccess> GetStaffAccessAsync(string email)
    {
        if (IsSystemAdmin(email))
        {
            return StaffAccess.Granted;
        }

        var statuses = await db.ClubUserPermissions
            .Where(permission => permission.Email == email)
            .Select(permission => permission.Status)
            .Distinct()
            .ToListAsync();
        return statuses.Contains(PermissionStatus.Active) ? StaffAccess.Granted
            : statuses.Count > 0 ? StaffAccess.Revoked
            : StaffAccess.None;
    }

    /// <summary>Returns the caller's email, or 403 SYSTEM_ADMIN_REQUIRED.</summary>
    public string RequireSystemAdmin()
    {
        var email = GetCurrentEmail();
        return IsSystemAdmin(email)
            ? email
            : throw ApiException.Forbidden(SystemAdminForbidden, "Chỉ quản trị hệ thống được thực hiện thao tác này.");
    }

    /// <summary>
    /// True when the caller is SYSTEM_ADMIN or holds one of <paramref name="roles"/> ACTIVE in the club.
    /// Read from the database on every call: a revoked permission stops working on the next request.
    /// </summary>
    public async Task<bool> HasClubRoleAsync(Guid clubId, params StaffRole[] roles)
    {
        var email = GetCurrentEmail();
        return IsSystemAdmin(email) || await db.ClubUserPermissions.AnyAsync(permission =>
            permission.ClubId == clubId &&
            permission.Email == email &&
            permission.Status == PermissionStatus.Active &&
            roles.Contains(permission.Role));
    }

    /// <summary>
    /// The caller's ACTIVE roles in the club (all three for SYSTEM_ADMIN). 403 like
    /// <see cref="RequireClubRoleAsync"/> when the caller has none of <paramref name="allowed"/>.
    /// </summary>
    public async Task<ClubCaller> RequireClubCallerAsync(Guid clubId, params StaffRole[] allowed)
    {
        var email = await RequireClubRoleAsync(clubId, allowed);
        if (IsSystemAdmin(email))
        {
            return new ClubCaller(email, true, new HashSet<StaffRole> { StaffRole.ClubManager, StaffRole.Recruiter, StaffRole.Interviewer });
        }

        var roles = await db.ClubUserPermissions
            .Where(permission => permission.ClubId == clubId && permission.Email == email &&
                                 permission.Status == PermissionStatus.Active)
            .Select(permission => permission.Role)
            .ToListAsync();
        return new ClubCaller(email, false, roles.ToHashSet());
    }

    /// <summary>
    /// Returns the caller's email, or 403: PERMISSION_REVOKED when the caller held one of these roles in the
    /// club but it was revoked (the frontend shows the "access revoked" screen), else CLUB_PERMISSION_REQUIRED.
    /// </summary>
    public async Task<string> RequireClubRoleAsync(Guid clubId, params StaffRole[] roles)
    {
        if (await HasClubRoleAsync(clubId, roles))
        {
            return GetCurrentEmail();
        }

        var email = GetCurrentEmail();
        var wasRevoked = await db.ClubUserPermissions.AnyAsync(permission =>
            permission.ClubId == clubId &&
            permission.Email == email &&
            permission.Status == PermissionStatus.Revoked &&
            roles.Contains(permission.Role));
        throw wasRevoked
            ? ApiException.Forbidden(PermissionRevoked, "Quyền của bạn trong câu lạc bộ này đã bị thu hồi.")
            : ApiException.Forbidden(ClubPermissionRequired, "Bạn không có quyền này trong câu lạc bộ.");
    }
}

/// <summary>Who is calling and which ACTIVE roles they hold in one club (read from the database).</summary>
public sealed record ClubCaller(string Email, bool IsSystemAdmin, IReadOnlySet<StaffRole> Roles)
{
    public bool IsManager => IsSystemAdmin || Roles.Contains(StaffRole.ClubManager);
    public bool IsRecruiter => Roles.Contains(StaffRole.Recruiter);
    /// <summary>Manager or recruiter: sees every application of the club's campaigns.</summary>
    public bool SeesAllApplications => IsManager || IsRecruiter;
}

/// <summary>Result of <see cref="ClubAccessService.GetStaffAccessAsync"/>.</summary>
public enum StaffAccess
{
    None,
    Granted,
    Revoked
}

public static class JwtClaims
{
    public const string Email = "email";
    public const string Name = "name";
}
