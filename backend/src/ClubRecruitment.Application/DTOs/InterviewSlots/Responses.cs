using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.InterviewSlots;

public sealed record InterviewSlotResponse(
    Guid Id,
    Guid CampaignId,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    InterviewMode Mode,
    string LocationOrLink,
    int Capacity,
    int BookedCount,
    int RemainingCapacity,
    InterviewSlotStatus Status,
    DateTime? CancelledAtUtc);

public sealed record AvailableSlotForApplicantResponse(
    Guid Id,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    InterviewMode Mode,
    string LocationOrLink,
    int RemainingCapacity);
