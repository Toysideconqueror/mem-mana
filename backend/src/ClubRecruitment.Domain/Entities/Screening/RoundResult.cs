using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Campaigns;

namespace ClubRecruitment.Domain.Entities.Screening;

// Schema first (T10/T11). Shared by both rounds: SCREENING (Duy, T10/T11) and INTERVIEW (Hưng, T18).

/// <summary>Stored and returned as PENDING, PASS, FAIL.</summary>
public enum RoundDecision
{
    Pending,
    Pass,
    Fail
}

/// <summary>
/// The decision of one round for one application. Internal until published: applicants only ever see a
/// published PASS/FAIL, never the note. Never deleted; edits after publishing are logged in RoundResultHistory.
/// </summary>
public sealed class RoundResult
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public RoundType RoundType { get; set; }
    public RoundDecision Decision { get; set; } = RoundDecision.Pending;

    /// <summary>Internal staff note. Never returned to applicants.</summary>
    public string? Note { get; set; }

    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? PublishedAt { get; set; }
    public string? PublishedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>One change of a published decision (T18: CLUB_MANAGER only, reason required).</summary>
public sealed class RoundResultHistory
{
    public Guid Id { get; set; }
    public Guid RoundResultId { get; set; }
    public RoundResult RoundResult { get; set; } = null!;
    public RoundDecision OldDecision { get; set; }
    public RoundDecision NewDecision { get; set; }
    public required string Reason { get; set; }
    public required string ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
}
