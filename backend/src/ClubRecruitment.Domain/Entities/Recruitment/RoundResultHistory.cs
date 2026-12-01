using ClubRecruitment.Domain.Common;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Domain.Entities.Recruitment;

public sealed class RoundResultHistory : BaseEntity
{
    public Guid RoundResultId { get; set; }
    public RoundResult? RoundResult { get; set; }

    public RoundDecision PreviousDecision { get; set; }
    public RoundDecision NewDecision { get; set; }

    public string Reason { get; set; } = string.Empty;
    public Guid ChangedByUserId { get; set; }
    public DateTime ChangedAtUtc { get; set; }
}
