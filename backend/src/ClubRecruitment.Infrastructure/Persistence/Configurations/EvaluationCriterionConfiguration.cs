using ClubRecruitment.Domain.Entities.Evaluations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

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
