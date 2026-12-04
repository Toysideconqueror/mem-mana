using ClubPass.Api.Common;
using ClubPass.Api.Features.Staff;
using ClubPass.Api.Infrastructure.Google;
using Microsoft.AspNetCore.Identity;

namespace ClubPass.Api.Features.Auth;

public sealed class AuthService(
    IConfiguration configuration,
    IGoogleTokenVerifier googleTokenVerifier,
    ClubAccessService access,
    StaffAccountService staffAccounts,
    UserManager<StaffUser> userManager)
{
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string GoogleNotConfigured = "GOOGLE_NOT_CONFIGURED";
    public const string GoogleTokenInvalid = "GOOGLE_TOKEN_INVALID";
    public const string GoogleEmailNotVerified = "GOOGLE_EMAIL_NOT_VERIFIED";
    public const string AccessNotGranted = "ACCESS_NOT_GRANTED";
    public const string PermissionRevoked = "PERMISSION_REVOKED";

    /// <summary>
    /// Google Sign-In for club staff. Order matters: verify the token, then check that this Gmail was
    /// granted access, and only then create/sign in the staff account. A Gmail without rights gets
    /// neither an account nor a JWT.
    /// </summary>
    public async Task<SignInResponse> SignInWithGoogleAsync(string idToken)
    {
        if (string.IsNullOrWhiteSpace(configuration["Google:ClientId"]))
        {
            throw new ApiException(StatusCodes.Status503ServiceUnavailable, GoogleNotConfigured,
                "Đăng nhập Google chưa được cấu hình trên máy chủ (Google__ClientId).");
        }

        var identity = await googleTokenVerifier.VerifyAsync(idToken)
                       ?? throw new ApiException(StatusCodes.Status401Unauthorized, GoogleTokenInvalid,
                           "Phiên đăng nhập Google không hợp lệ hoặc đã hết hạn. Vui lòng thử lại.");

        if (!identity.EmailVerified || string.IsNullOrWhiteSpace(identity.Email))
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, GoogleEmailNotVerified,
                "Email của tài khoản Google chưa được xác minh.");
        }

        var email = EmailAddress.Normalize(identity.Email);
        switch (await access.GetStaffAccessAsync(email))
        {
            case StaffAccess.None:
                throw ApiException.Forbidden(AccessNotGranted,
                    "Gmail này chưa được cấp quyền quản trị. Liên hệ Quản lý CLB để được cấp quyền.");
            case StaffAccess.Revoked:
                throw ApiException.Forbidden(PermissionRevoked,
                    "Quyền của Gmail này đã bị thu hồi. Liên hệ Quản lý CLB nếu cần cấp lại.");
        }

        var (user, token) = await staffAccounts.SignInWithGoogleAsync(email, identity.Name, identity.Subject);
        return new SignInResponse(token.AccessToken, token.ExpiresAt, await staffAccounts.GetMeAsync(user));
    }

    /// <summary>
    /// Sign-in with a prepared staff account (see <see cref="StaffAccountSeeder"/>). Wrong user name and wrong
    /// password give the same answer, so the response never says which accounts exist. Rights are checked the
    /// same way as for Google: an account whose permissions were all revoked cannot sign in.
    /// </summary>
    public async Task<SignInResponse> SignInWithPasswordAsync(string username, string password)
    {
        var user = await userManager.FindByNameAsync(username.Trim());
        if (user is null || !await userManager.HasPasswordAsync(user) || string.IsNullOrEmpty(user.Email))
        {
            throw WrongCredentials();
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            throw Locked();
        }

        if (!await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.AccessFailedAsync(user);
            throw await userManager.IsLockedOutAsync(user) ? Locked() : WrongCredentials();
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var email = EmailAddress.Normalize(user.Email);
        switch (await access.GetStaffAccessAsync(email))
        {
            case StaffAccess.None:
                throw ApiException.Forbidden(AccessNotGranted,
                    "Tài khoản này chưa được cấp quyền. Liên hệ Quản lý CLB để được cấp quyền.");
            case StaffAccess.Revoked:
                throw ApiException.Forbidden(PermissionRevoked,
                    "Quyền của tài khoản này đã bị thu hồi. Liên hệ Quản lý CLB nếu cần cấp lại.");
        }

        var (signedIn, token) = await staffAccounts.SignInAsync(email, null);
        return new SignInResponse(token.AccessToken, token.ExpiresAt, await staffAccounts.GetMeAsync(signedIn));
    }

    private static ApiException WrongCredentials() =>
        new(StatusCodes.Status401Unauthorized, InvalidCredentials, "Sai tên đăng nhập hoặc mật khẩu.");

    private static ApiException Locked() =>
        new(StatusCodes.Status423Locked, AccountLocked, "Tài khoản tạm khóa 5 phút vì nhập sai mật khẩu nhiều lần. Vui lòng thử lại sau.");
}
