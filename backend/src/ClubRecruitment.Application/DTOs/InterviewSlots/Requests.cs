using System.ComponentModel.DataAnnotations;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.InterviewSlots;

public sealed record CreateInterviewSlotRequest(
    [Required] Guid CampaignId,
    [Required] DateTime StartAtUtc,
    [Required] DateTime EndAtUtc,
    [Required] InterviewMode Mode,
    [Required][MaxLength(500)] string LocationOrLink,
    int Capacity);

public sealed record UpdateInterviewSlotRequest(
    [Required] DateTime StartAtUtc,
    [Required] DateTime EndAtUtc,
    [Required] InterviewMode Mode,
    [Required][MaxLength(500)] string LocationOrLink,
    int Capacity,
    InterviewSlotStatus Status = InterviewSlotStatus.OPEN);
