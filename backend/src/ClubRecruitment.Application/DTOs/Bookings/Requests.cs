namespace ClubRecruitment.Application.DTOs.Bookings;

public sealed record CreateBookingRequest(
    Guid ApplicationId,
    Guid InterviewSlotId);

public sealed record RescheduleBookingRequest(
    Guid NewInterviewSlotId);
