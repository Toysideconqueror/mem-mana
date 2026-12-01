using ClubRecruitment.Domain.Entities.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Applications;

public sealed class ApplicationAnswerConfiguration : IEntityTypeConfiguration<ApplicationAnswer>
{
    public void Configure(EntityTypeBuilder<ApplicationAnswer> builder)
    {
        builder.ToTable("application_answers");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.QuestionPromptSnapshot).HasMaxLength(1000).IsRequired();

        builder.Property(x => x.QuestionTypeSnapshot)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.AvailableOptionsSnapshotJson).HasMaxLength(4000);
        builder.Property(x => x.AnswerText).HasMaxLength(4000);
        builder.Property(x => x.SelectedOptionsSnapshotJson).HasMaxLength(4000);

        builder.HasOne(x => x.Application)
            .WithMany(a => a.Answers)
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Question)
            .WithMany()
            .HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ApplicationId, x.QuestionId })
            .IsUnique();
    }
}
