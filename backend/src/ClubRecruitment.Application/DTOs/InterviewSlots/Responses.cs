namespace ClubRecruitment.Application.DTOs.InterviewSlots;

public sealed record InterviewerBriefDto(
    Guid Id,
    string FullName,
    string Email);

public sealed record InterviewSlotDto(
    Guid Id,
    Guid CampaignId,
    int RoundNumber,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    string Location,
    int Capacity,
    int BookedCount,
    int AvailableSeats,
    IReadOnlyList<InterviewerBriefDto> Interviewers);
