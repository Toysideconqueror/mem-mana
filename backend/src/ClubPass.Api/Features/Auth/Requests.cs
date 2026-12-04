using System.ComponentModel.DataAnnotations;

namespace ClubPass.Api.Features.Auth;

/// <summary>The ID token (credential) returned by Google Identity Services on the web app.</summary>
public sealed record GoogleSignInRequest([Required(ErrorMessage = "Thiếu Google ID token."), MaxLength(4096)] string IdToken);

/// <summary>Staff sign-in with one of the prepared accounts (user name + password).</summary>
public sealed record PasswordSignInRequest(
    [Required(ErrorMessage = "Nhập tên đăng nhập."), MaxLength(100, ErrorMessage = "Tên đăng nhập tối đa 100 ký tự.")] string Username,
    [Required(ErrorMessage = "Nhập mật khẩu."), MaxLength(200, ErrorMessage = "Mật khẩu tối đa 200 ký tự.")] string Password);
