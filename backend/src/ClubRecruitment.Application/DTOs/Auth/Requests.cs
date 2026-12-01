using System.ComponentModel.DataAnnotations;

namespace ClubRecruitment.Application.DTOs.Auth;

public sealed record GoogleLoginRequest(
    [Required] string IdToken);
