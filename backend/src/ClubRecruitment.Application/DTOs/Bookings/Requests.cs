using System.ComponentModel.DataAnnotations;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Bookings;

public sealed record CreateBookingRequest(
    [Required] Guid SlotId,
    [MaxLength(128)] string? IdempotencyKey = null);

public sealed record RescheduleBookingRequest(
    [Required] Guid NewSlotId,
    [MaxLength(500)] string? Reason = null,
    [MaxLength(128)] string? IdempotencyKey = null);

public sealed record MarkAttendanceRequest(
    [Required] AttendanceStatus AttendanceStatus);
