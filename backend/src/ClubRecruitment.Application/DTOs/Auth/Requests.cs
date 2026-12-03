using System.ComponentModel.DataAnnotations;

namespace ClubRecruitment.Application.DTOs.Auth;

/// <summary>The ID token (credential) returned by Google Identity Services on the web app.</summary>
public sealed record GoogleSignInRequest([Required(ErrorMessage = "Thiếu Google ID token."), MaxLength(4096)] string IdToken);
