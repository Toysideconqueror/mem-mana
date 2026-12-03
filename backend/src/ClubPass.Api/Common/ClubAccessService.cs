using System.Security.Claims;

namespace ClubPass.Api.Common;

/// <summary>
/// The one place that decides what the signed-in staff member may do. Never trust a role, email or
/// clubId sent by the frontend: the JWT only says who the caller is, and rights are read again on
/// every request (SYSTEM_ADMIN from configuration; club roles from ClubUserPermission, added in T4),
/// so revoking a permission takes effect on the next request.
/// </summary>
public sealed class ClubAccessService(IHttpContextAccessor httpContextAccessor, IConfiguration configuration)
{
    public const string SystemAdminForbidden = "SYSTEM_ADMIN_REQUIRED";

    private readonly HashSet<string> _systemAdmins = (configuration["Auth:SystemAdminEmails"] ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(EmailAddress.Normalize)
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
    /// SYSTEM_ADMIN for now; T4 adds "has at least one ACTIVE ClubUserPermission".
    /// </summary>
    public Task<bool> HasStaffAccessAsync(string email) => Task.FromResult(IsSystemAdmin(email));

    /// <summary>Returns the caller's email, or 403 SYSTEM_ADMIN_REQUIRED.</summary>
    public string RequireSystemAdmin()
    {
        var email = GetCurrentEmail();
        return IsSystemAdmin(email)
            ? email
            : throw ApiException.Forbidden(SystemAdminForbidden, "Chỉ quản trị hệ thống được thực hiện thao tác này.");
    }
}

public static class JwtClaims
{
    public const string Email = "email";
    public const string Name = "name";
}
