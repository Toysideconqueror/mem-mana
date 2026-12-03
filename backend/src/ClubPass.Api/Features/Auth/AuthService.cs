using ClubPass.Api.Common;
using ClubPass.Api.Features.Staff;
using ClubPass.Api.Infrastructure.Google;

namespace ClubPass.Api.Features.Auth;

public sealed class AuthService(
    IConfiguration configuration,
    IGoogleTokenVerifier googleTokenVerifier,
    ClubAccessService access,
    StaffAccountService staffAccounts)
{
    public const string GoogleNotConfigured = "GOOGLE_NOT_CONFIGURED";
    public const string GoogleTokenInvalid = "GOOGLE_TOKEN_INVALID";
    public const string GoogleEmailNotVerified = "GOOGLE_EMAIL_NOT_VERIFIED";
    public const string AccessNotGranted = "ACCESS_NOT_GRANTED";
    public const string PermissionRevoked = ClubAccessService.PermissionRevoked;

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
}
