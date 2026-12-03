using ClubPass.Api.Common;
using ClubPass.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Identity;

namespace ClubPass.Api.Features.Staff;

public sealed class StaffAccountService(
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
        var user = await userManager.FindByEmailAsync(normalized);

        if (user is null)
        {
            user = new StaffUser
            {
                Id = Guid.CreateVersion7(),
                UserName = normalized,
                Email = normalized,
                EmailConfirmed = true,
                DisplayName = Clean(name),
                CreatedAt = now
            };
            Ensure(await userManager.CreateAsync(user));
        }
        else if (Clean(name) is { } displayName)
        {
            user.DisplayName = displayName;
        }

        user.LastLoginAt = now;
        Ensure(await userManager.UpdateAsync(user));
        return (user, tokens.Issue(user.Id, normalized, user.DisplayName));
    }

    public async Task<MeResponse> GetMeAsync()
    {
        var email = access.GetCurrentEmail();
        // The account is read again on every call: a deleted account stops working immediately.
        var user = await userManager.FindByEmailAsync(email)
                   ?? throw new ApiException(StatusCodes.Status401Unauthorized, AccountNotFound,
                       "Tài khoản nhân sự không còn tồn tại. Vui lòng đăng nhập lại.");

        // Club roles come from ClubUserPermission (T4); until then the list is empty.
        return new MeResponse(user.Id, email, user.DisplayName, access.IsSystemAdmin(email), []);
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
