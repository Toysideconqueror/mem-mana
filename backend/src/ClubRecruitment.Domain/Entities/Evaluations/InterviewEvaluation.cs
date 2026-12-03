using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Slots;

namespace ClubRecruitment.Domain.Entities.Evaluations;

/// <summary>
/// T16: one scoring criterion of a campaign's interview round (e.g. "Giao tiếp", 1–5). Never deleted: a criterion
/// no longer used is set inactive, so submitted evaluations keep their scores.
/// </summary>
public sealed class EvaluationCriterion
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign Campaign { get; set; } = null!;
    public required string Name { get; set; }
    public string? Description { get; set; }
    public int MinScore { get; set; }
    public int MaxScore { get; set; }
    public int Order { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Stored and returned as DRAFT, SUBMITTED.</summary>
public enum EvaluationStatus
{
    Draft,
    Submitted
}

/// <summary>
/// T16: the interview evaluation one interviewer writes for one application (one per interviewer and
/// application). A DRAFT is private to its author; SUBMITTED is final. Never shown to applicants, never deleted.
/// </summary>
public sealed class InterviewEvaluation
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    /// <summary>The slot the applicant was booked in when the evaluation was started.</summary>
    public Guid SlotId { get; set; }
    public InterviewSlot Slot { get; set; } = null!;

    /// <summary>Normalized Gmail of the author.</summary>
    public required string InterviewerEmail { get; set; }

    public EvaluationStatus Status { get; set; } = EvaluationStatus.Draft;

    /// <summary>Overall internal comment.</summary>
    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public List<EvaluationDetail> Details { get; set; } = [];
}

/// <summary>T16: the score (and optional comment) of one criterion in one evaluation.</summary>
public sealed class EvaluationDetail
{
    public Guid Id { get; set; }
    public Guid EvaluationId { get; set; }
    public InterviewEvaluation Evaluation { get; set; } = null!;
    public Guid CriterionId { get; set; }
    public EvaluationCriterion Criterion { get; set; } = null!;
    public int Score { get; set; }
    public string? Comment { get; set; }
}
