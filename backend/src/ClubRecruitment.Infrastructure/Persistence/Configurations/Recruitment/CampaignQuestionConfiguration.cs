using ClubRecruitment.Domain.Entities.Recruitment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Recruitment;

public sealed class CampaignQuestionConfiguration : IEntityTypeConfiguration<CampaignQuestion>
{
    public void Configure(EntityTypeBuilder<CampaignQuestion> builder)
    {
        builder.ToTable("campaign_questions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Prompt).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);

        builder.Property(x => x.QuestionType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasOne(x => x.Campaign)
            .WithMany(c => c.Questions)
            .HasForeignKey(x => x.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.CampaignId, x.IsActive, x.DisplayOrder });
    }
}

public sealed class CampaignQuestionOptionConfiguration : IEntityTypeConfiguration<CampaignQuestionOption>
{
    public void Configure(EntityTypeBuilder<CampaignQuestionOption> builder)
    {
        builder.ToTable("campaign_question_options");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Value).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Label).HasMaxLength(500).IsRequired();

        builder.HasOne(x => x.Question)
            .WithMany(q => q.Options)
            .HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.QuestionId, x.Value })
            .IsUnique();

        builder.HasIndex(x => new { x.QuestionId, x.IsActive, x.DisplayOrder });
    }
}
