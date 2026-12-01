using System.ComponentModel.DataAnnotations;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Results;

public sealed record RecordRound2DecisionRequest(
    [Required] RoundDecision Decision,
    [MaxLength(2000)] string? InternalNote);

public sealed record OverridePublishedResultRequest(
    [Required] RoundDecision NewDecision,
    [Required][MaxLength(1000)] string Reason);
