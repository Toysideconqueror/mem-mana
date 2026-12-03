using ClubPass.Api.Features.Applications;
using ClubPass.Api.Features.Campaigns;
using ClubPass.Api.Features.Slots;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Evaluations;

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

public sealed class EvaluationCriterionConfiguration : IEntityTypeConfiguration<EvaluationCriterion>
{
    public void Configure(EntityTypeBuilder<EvaluationCriterion> builder)
    {
        builder.ToTable("EvaluationCriteria", table =>
        {
            table.HasCheckConstraint("CK_EvaluationCriteria_ScoreRange",
                "\"MinScore\" >= 0 AND \"MinScore\" < \"MaxScore\" AND \"MaxScore\" <= 100");
            table.HasCheckConstraint("CK_EvaluationCriteria_Name", "btrim(\"Name\") <> ''");
        });
        builder.HasKey(criterion => criterion.Id);
        builder.Property(criterion => criterion.Name).HasMaxLength(200);
        builder.Property(criterion => criterion.Description).HasMaxLength(1000);
        builder.HasIndex(criterion => new { criterion.CampaignId, criterion.Order });
        builder.HasOne(criterion => criterion.Campaign)
            .WithMany()
            .HasForeignKey(criterion => criterion.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InterviewEvaluationConfiguration : IEntityTypeConfiguration<InterviewEvaluation>
{
    public void Configure(EntityTypeBuilder<InterviewEvaluation> builder)
    {
        builder.ToTable("InterviewEvaluations", table =>
        {
            table.HasCheckConstraint("CK_InterviewEvaluations_Submitted",
                "(\"Status\" = 'DRAFT' AND \"SubmittedAt\" IS NULL) OR " +
                "(\"Status\" = 'SUBMITTED' AND \"SubmittedAt\" IS NOT NULL)");
            table.HasCheckConstraint("CK_InterviewEvaluations_Email",
                "\"InterviewerEmail\" ~ '^[!-?A-~]+@[!-?A-~]+$' AND \"InterviewerEmail\" = lower(\"InterviewerEmail\")");
        });
        builder.HasKey(evaluation => evaluation.Id);
        builder.Property(evaluation => evaluation.InterviewerEmail).HasMaxLength(320);
        builder.Property(evaluation => evaluation.Comment).HasMaxLength(4000);
        // One evaluation per interviewer and application: a second POST (or a double click) cannot add another.
        builder.HasIndex(evaluation => new { evaluation.ApplicationId, evaluation.InterviewerEmail })
            .IsUnique()
            .HasDatabaseName("UX_InterviewEvaluations_ApplicationInterviewer");
        builder.HasOne(evaluation => evaluation.Application)
            .WithMany()
            .HasForeignKey(evaluation => evaluation.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(evaluation => evaluation.Slot)
            .WithMany()
            .HasForeignKey(evaluation => evaluation.SlotId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(evaluation => evaluation.Details)
            .WithOne(detail => detail.Evaluation)
            .HasForeignKey(detail => detail.EvaluationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EvaluationDetailConfiguration : IEntityTypeConfiguration<EvaluationDetail>
{
    public void Configure(EntityTypeBuilder<EvaluationDetail> builder)
    {
        builder.ToTable("EvaluationDetails");
        builder.HasKey(detail => detail.Id);
        builder.Property(detail => detail.Comment).HasMaxLength(1000);
        builder.HasIndex(detail => new { detail.EvaluationId, detail.CriterionId }).IsUnique();
        builder.HasOne(detail => detail.Criterion)
            .WithMany()
            .HasForeignKey(detail => detail.CriterionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
