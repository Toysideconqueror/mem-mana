using System.Text.Json;
using ClubPass.Api.Common;
using ClubPass.Api.Features.StaffPermissions;
using ClubPass.Api.Infrastructure.Auth;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClubPass.Api.Features.Staff;

public sealed class StaffAccountService(
    AppDbContext db,
    UserManager<StaffUser> userManager,
    ClubAccessService access,
    JwtTokenService tokens,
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

    public const string GoogleAccountMismatch = "GOOGLE_ACCOUNT_MISMATCH";
    public const string GoogleProvider = "Google";

    /// <summary>
    /// Google Sign-In (T5), called only after the Gmail's rights were checked. Links the Google account
    /// (subject id) on first sign-in; afterwards only that same Google account may use this email.
    /// </summary>
    public async Task<(StaffUser User, IssuedToken Token)> SignInWithGoogleAsync(string email, string? name, string googleSubject)
    {
        var linked = await userManager.FindByLoginAsync(GoogleProvider, googleSubject);
        if (linked is not null && !string.Equals(linked.Email, EmailAddress.Normalize(email), StringComparison.Ordinal))
        {
            throw ApiException.Forbidden(GoogleAccountMismatch, "Tài khoản Google này đã gắn với một email khác.");
        }

        var (user, token) = await SignInAsync(email, name);
        if (linked is null)
        {
            var logins = await userManager.GetLoginsAsync(user);
            if (logins.Any(login => login.LoginProvider == GoogleProvider && login.ProviderKey != googleSubject))
            {
                throw ApiException.Forbidden(GoogleAccountMismatch, "Email này đã gắn với một tài khoản Google khác.");
            }

            if (logins.All(login => login.LoginProvider != GoogleProvider))
            {
                var result = await userManager.AddLoginAsync(user, new UserLoginInfo(GoogleProvider, googleSubject, GoogleProvider));
                // A parallel first sign-in may have linked it a moment earlier; anything else is a real error.
                if (!result.Succeeded && result.Errors.All(e => e.Code != "LoginAlreadyAssociated"))
                {
                    Ensure(result);
                }
            }
        }

        return (user, token);
    }

    public async Task<MeResponse> GetMeAsync()
    {
        var email = access.GetCurrentEmail();
        // The account is read again on every call: a deleted account stops working immediately.
        var user = await userManager.FindByEmailAsync(email)
                   ?? throw new ApiException(StatusCodes.Status401Unauthorized, AccountNotFound,
                       "Tài khoản nhân sự không còn tồn tại. Vui lòng đăng nhập lại.");
        return await GetMeAsync(user);
    }

    public async Task<MeResponse> GetMeAsync(StaffUser user)
    {
        var email = user.Email!;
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
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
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
