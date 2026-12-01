using System.ComponentModel.DataAnnotations;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Screening;

public sealed record RecordScreeningDecisionRequest(
    [Required] RoundDecision Decision,
    [MaxLength(2000)] string? InternalNote);

public sealed record PublishScreeningResultsRequest(
    [Required] DateTime BookingDeadlineUtc);
