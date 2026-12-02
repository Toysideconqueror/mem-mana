using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Bookings;

public sealed record BookingDto(
    Guid Id,
    Guid ApplicationId,
    Guid CampaignId,
    string CampaignTitle,
    Guid InterviewSlotId,
    int RoundNumber,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    string Location,
    BookingStatus Status,
    DateTime CreatedAtUtc);
