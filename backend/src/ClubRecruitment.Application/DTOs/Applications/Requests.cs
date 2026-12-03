using System.ComponentModel.DataAnnotations;
using ClubRecruitment.Domain.Entities.Applications;

namespace ClubRecruitment.Application.DTOs.Applications;

/// <summary>The public application form: exactly the 7 fields + the required consent checkbox.</summary>
public sealed record SubmitApplicationRequest(
    [Required(ErrorMessage = "Họ và tên là bắt buộc."), MaxLength(150)]
    string FullName,
    [Required(ErrorMessage = "MSSV là bắt buộc."), MaxLength(20),
     RegularExpression(@"^\s*[A-Za-z0-9]{4,20}\s*$", ErrorMessage = "MSSV chỉ gồm chữ và số.")]
    string StudentId,
    [Required(ErrorMessage = "Ngành là bắt buộc."), MaxLength(150)]
    string Major,
    [Required(ErrorMessage = "Kì học là bắt buộc."), MaxLength(20)]
    string Semester,
    [Required(ErrorMessage = "Email là bắt buộc."), EmailAddress(ErrorMessage = "Email không hợp lệ."), MaxLength(320)]
    string Email,
    [Required(ErrorMessage = "Số điện thoại là bắt buộc."),
     RegularExpression(@"^\s*(\+84|0)[0-9]{9,10}\s*$", ErrorMessage = "Số điện thoại không hợp lệ.")]
    string PhoneNumber,
    [Required(ErrorMessage = "Link Facebook là bắt buộc."), MaxLength(500)]
    string FacebookUrl,
    /// <summary>The consent checkbox. Must be true (CONSENT_REQUIRED).</summary>
    bool ConsentAccepted);
