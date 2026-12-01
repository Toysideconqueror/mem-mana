using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Evaluations;

public sealed class EvaluationCriterionConfiguration : IEntityTypeConfiguration<EvaluationCriterion>
{
    public void Configure(EntityTypeBuilder<EvaluationCriterion> builder)
    {
        builder.ToTable("evaluation_criteria");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.MinScore).HasPrecision(6, 2);
        builder.Property(x => x.MaxScore).HasPrecision(6, 2);
        builder.Property(x => x.Weight).HasPrecision(6, 2);

        builder.HasOne(x => x.Campaign)
            .WithMany()
            .HasForeignKey(x => x.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.CampaignId, x.IsActive, x.DisplayOrder });
    }
}

public sealed class InterviewEvaluationConfiguration : IEntityTypeConfiguration<InterviewEvaluation>
{
    public void Configure(EntityTypeBuilder<InterviewEvaluation> builder)
    {
        builder.ToTable("interview_evaluations");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.OverallComment).HasMaxLength(4000);
        builder.Property(x => x.TotalWeightedScore).HasPrecision(10, 2);

        builder.HasOne(x => x.Application)
            .WithMany()
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Slot)
            .WithMany()
            .HasForeignKey(x => x.SlotId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Interviewer)
            .WithMany()
            .HasForeignKey(x => x.InterviewerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ApplicationId, x.InterviewerUserId })
            .IsUnique();
    }
}

public sealed class EvaluationDetailConfiguration : IEntityTypeConfiguration<EvaluationDetail>
{
    public void Configure(EntityTypeBuilder<EvaluationDetail> builder)
    {
        builder.ToTable("evaluation_details");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Score).HasPrecision(6, 2);
        builder.Property(x => x.Comment).HasMaxLength(2000);

        builder.HasOne(x => x.Evaluation)
            .WithMany(e => e.Details)
            .HasForeignKey(x => x.EvaluationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Criterion)
            .WithMany()
            .HasForeignKey(x => x.CriterionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.EvaluationId, x.CriterionId })
            .IsUnique();
    }
}

public sealed class EvaluationViewPermissionConfiguration : IEntityTypeConfiguration<EvaluationViewPermission>
{
    public void Configure(EntityTypeBuilder<EvaluationViewPermission> builder)
    {
        builder.ToTable("evaluation_view_permissions");

        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Campaign)
            .WithMany()
            .HasForeignKey(x => x.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Viewer)
            .WithMany()
            .HasForeignKey(x => x.ViewerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Slot)
            .WithMany()
            .HasForeignKey(x => x.SlotId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Evaluation)
            .WithMany()
            .HasForeignKey(x => x.EvaluationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.GrantedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CampaignId, x.ViewerUserId, x.IsActive });
    }
}
