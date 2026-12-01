using ClubRecruitment.Domain.Entities.Recruitment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Recruitment;

public sealed class CampaignRoundConfiguration : IEntityTypeConfiguration<CampaignRound>
{
    public void Configure(EntityTypeBuilder<CampaignRound> builder)
    {
        builder.ToTable("campaign_rounds");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RoundType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(2000);

        builder.HasOne(x => x.Campaign)
            .WithMany(c => c.Rounds)
            .HasForeignKey(x => x.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.CampaignId, x.RoundType })
            .IsUnique();
    }
}
