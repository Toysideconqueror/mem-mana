using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Recruitment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Recruitment;

public sealed class RoundResultConfiguration : IEntityTypeConfiguration<RoundResult>
{
    public void Configure(EntityTypeBuilder<RoundResult> builder)
    {
        builder.ToTable("round_results");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Decision)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.InternalNote)
            .HasMaxLength(2000);

        builder.Property(x => x.EmailNotificationError)
            .HasMaxLength(1000);

        builder.HasOne(x => x.Application)
            .WithMany()
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.CampaignRound)
            .WithMany()
            .HasForeignKey(x => x.CampaignRoundId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.DecidedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.PublishedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ApplicationId, x.CampaignRoundId })
            .IsUnique();

        builder.HasIndex(x => new { x.CampaignRoundId, x.Decision, x.IsPublished });
    }
}

public sealed class RoundResultHistoryConfiguration : IEntityTypeConfiguration<RoundResultHistory>
{
    public void Configure(EntityTypeBuilder<RoundResultHistory> builder)
    {
        builder.ToTable("round_result_histories");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.PreviousDecision)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.NewDecision)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.Reason)
            .HasMaxLength(1000)
            .IsRequired();

        builder.HasOne(x => x.RoundResult)
            .WithMany()
            .HasForeignKey(x => x.RoundResultId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.RoundResultId, x.ChangedAtUtc });
    }
}
