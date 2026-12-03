using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Domain.Entities.Bookings;
using ClubRecruitment.Domain.Entities.Slots;

namespace ClubRecruitment.Application.DTOs.Bookings;

/// <summary>A slot as an invited applicant sees it: no staff names, no other applicants, only free seats.</summary>
public sealed record AvailableSlotResponse(
    Guid Id,
    DateTime StartAt,
    DateTime EndAt,
    SlotMode Mode,
    string? Location,
    int RemainingSeats,
    bool IsFull);

/// <summary>GET /api/public/my-application/slots.</summary>
public sealed record MySlotsResponse(
    DateTime BookingDeadline,
    /// <summary>False once the deadline passed or the campaign was cancelled.</summary>
    bool CanBook,
    Guid? CurrentSlotId,
    List<AvailableSlotResponse> Slots);

/// <summary>One row of GET /api/applications/{id}/booking-history (staff). Actor: APPLICANT or a staff email.</summary>
public sealed record BookingHistoryResponse(
    Guid Id,
    BookingAction Action,
    Guid? OldSlotId,
    DateTime? OldSlotStartAt,
    Guid? NewSlotId,
    DateTime? NewSlotStartAt,
    string Actor,
    DateTime CreatedAt);

/// <summary>Booking and change answer: the applicant's current booking.</summary>
public sealed record MyBookingResponse(MyBookingSlotResponse Booking, bool Replayed);
