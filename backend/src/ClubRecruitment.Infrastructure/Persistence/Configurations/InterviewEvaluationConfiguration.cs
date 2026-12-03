using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Evaluations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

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
