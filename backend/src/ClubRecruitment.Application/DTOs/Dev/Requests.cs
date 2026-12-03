using System.ComponentModel.DataAnnotations;
using ClubRecruitment.Application.Common;

namespace ClubRecruitment.Application.DTOs.Dev;

public sealed record DevLoginRequest(
    [Required(ErrorMessage = "Email là bắt buộc."), EmailAddress(ErrorMessage = "Email không hợp lệ."), MaxLength(320)]
    string Email,
    [MaxLength(150)] string? Name = null);
