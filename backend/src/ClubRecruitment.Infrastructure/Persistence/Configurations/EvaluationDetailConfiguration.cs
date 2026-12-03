using ClubRecruitment.Domain.Entities.Evaluations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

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
