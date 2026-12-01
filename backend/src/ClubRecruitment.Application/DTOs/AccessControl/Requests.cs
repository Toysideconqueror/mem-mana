using System.ComponentModel.DataAnnotations;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.AccessControl;

public sealed record GrantClubPermissionRequest(
    [Required] Guid ClubId,
    [Required][EmailAddress][MaxLength(256)] string Email,
    [Required] ClubRole Role);
