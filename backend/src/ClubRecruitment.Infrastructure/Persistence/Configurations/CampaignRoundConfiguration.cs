using ClubRecruitment.Domain.Entities.Campaigns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class CampaignRoundConfiguration : IEntityTypeConfiguration<CampaignRound>
{
    public void Configure(EntityTypeBuilder<CampaignRound> builder)
    {
        builder.ToTable("CampaignRounds");
        builder.HasKey(round => round.Id);
        builder.Property(round => round.Name).HasMaxLength(100);
        builder.HasIndex(round => new { round.CampaignId, round.RoundType }).IsUnique();
        builder.HasOne(round => round.Campaign)
            .WithMany(campaign => campaign.Rounds)
            .HasForeignKey(round => round.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
