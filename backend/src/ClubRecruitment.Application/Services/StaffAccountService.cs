using System.Text.Json;
using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Staff;
using ClubRecruitment.Domain.Entities.Staff;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class StaffAccountService(
    IAppDbContext db,
    IDatabaseErrors dbErrors,
    UserManager<StaffUser> userManager,
    ClubAccessService access,
    IJwtTokenService tokens,
    TimeProvider timeProvider)
{
    public const string AccountNotFound = "STAFF_ACCOUNT_NOT_FOUND";

    /// <summary>
    /// Finds or creates the staff account for an email already proven by the caller (Google ID token
    /// in T5, dev login in Development), records the sign-in and issues a JWT. Grants no club rights.
    /// </summary>
    public async Task<(StaffUser User, IssuedToken Token)> SignInAsync(string email, string? name)
    {
        var normalized = EmailAddress.Normalize(email);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var user = await userManager.FindByEmailAsync(normalized) ?? await CreateAsync(normalized, name, now);

        // Sign-in bookkeeping is written directly, not through UserManager.UpdateAsync: that call checks the
        // concurrency stamp, so two sign-ins at the same moment would make one of them fail.
        var displayName = Clean(name) ?? user.DisplayName;
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(setters => setters
            .SetProperty(u => u.LastLoginAt, now)
            .SetProperty(u => u.DisplayName, displayName));

        return (user, tokens.Issue(user.Id, normalized, displayName));
    }

    public async Task<MeResponse> GetMeAsync()
    {
        var email = access.GetCurrentEmail();
        // The account is read again on every call: a deleted account stops working immediately.
        var user = await userManager.FindByEmailAsync(email)
                   ?? throw new ApiException(401, AccountNotFound,
                       "Tài khoản nhân sự không còn tồn tại. Vui lòng đăng nhập lại.");

        // Club roles are the caller's ACTIVE ClubUserPermission rows (T4), read again on every call.
        var grants = await db.ClubUserPermissions.AsNoTracking()
            .Where(permission => permission.Email == email && permission.Status == PermissionStatus.Active)
            .Select(permission => new { permission.ClubId, ClubName = permission.Club.Name, permission.Role })
            .ToListAsync();
        var clubs = grants
            .GroupBy(grant => (grant.ClubId, grant.ClubName))
            .OrderBy(club => club.Key.ClubName, StringComparer.Ordinal)
            .ThenBy(club => club.Key.ClubId)
            .Select(club => new MeClubResponse(club.Key.ClubId, club.Key.ClubName, club
                .Select(grant => grant.Role)
                .Order()
                .Select(role => JsonNamingPolicy.SnakeCaseUpper.ConvertName(role.ToString()))
                .ToList()))
            .ToList();

        return new MeResponse(user.Id, email, user.DisplayName, access.IsSystemAdmin(email), clubs);
    }

    /// <summary>
    /// Creates the account. If a parallel first sign-in with the same Gmail created it a moment earlier
    /// (Identity's duplicate check or the unique index catches it), use that account instead of failing.
    /// </summary>
    private async Task<StaffUser> CreateAsync(string email, string? name, DateTime now)
    {
        var user = new StaffUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = Clean(name),
            CreatedAt = now
        };

        try
        {
            var result = await userManager.CreateAsync(user);
            if (result.Succeeded)
            {
                return user;
            }

            if (!result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                Ensure(result);
            }
        }
        catch (DbUpdateException ex) when (dbErrors.IsUniqueViolation(ex))
        {
            db.Entry(user).State = EntityState.Detached;
        }

        return await userManager.FindByEmailAsync(email)
               ?? throw new InvalidOperationException("Staff account was neither created nor found.");
    }

    private static string? Clean(string? name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Staff account update failed: " + string.Join("; ", result.Errors.Select(e => e.Code)));
        }
    }
}
