namespace ClubRecruitment.Application.DTOs.InterviewSlots;

public sealed record CreateInterviewSlotRequest(
    int RoundNumber,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    string Location,
    int Capacity);
