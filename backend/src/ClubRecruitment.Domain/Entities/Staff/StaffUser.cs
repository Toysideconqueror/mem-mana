using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.AspNetCore.Identity;

namespace ClubRecruitment.Domain.Entities.Staff;

/// <summary>
/// A club staff account (ASP.NET Core Identity). Applicants never get one. Staff have no password:
/// they sign in with Google (T5), linked through AspNetUserLogins. Having an account grants nothing:
/// rights come from SYSTEM_ADMIN configuration and ClubUserPermission (T4).
/// </summary>
public sealed class StaffUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}
