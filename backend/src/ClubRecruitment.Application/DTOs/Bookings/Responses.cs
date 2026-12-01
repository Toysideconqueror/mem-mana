using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Bookings;

public sealed record BookingResponse(
    Guid Id,
    Guid ApplicationId,
    Guid SlotId,
    DateTime SlotStartAtUtc,
    DateTime SlotEndAtUtc,
    InterviewMode Mode,
    string LocationOrLink,
    BookingStatus Status,
    AttendanceStatus AttendanceStatus,
    DateTime BookedAtUtc,
    DateTime? LastRescheduledAtUtc);

public sealed record BookingHistoryResponse(
    Guid Id,
    Guid BookingId,
    Guid ApplicationId,
    Guid? OldSlotId,
    Guid NewSlotId,
    DateTime ChangedAtUtc,
    BookingActorType ActorType,
    Guid? ActorUserId,
    string? Reason);
