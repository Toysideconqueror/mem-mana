using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class RecruitmentCampaignConfiguration : IEntityTypeConfiguration<RecruitmentCampaign>
{
    public void Configure(EntityTypeBuilder<RecruitmentCampaign> builder)
    {
        builder.ToTable("RecruitmentCampaigns", table =>
            table.HasCheckConstraint("CK_RecruitmentCampaigns_OpenBeforeClose", "\"OpenAt\" < \"CloseAt\""));
        builder.HasKey(campaign => campaign.Id);
        builder.Property(campaign => campaign.Title).HasMaxLength(200);
        builder.Property(campaign => campaign.Description).HasMaxLength(4000);
        builder.Property(campaign => campaign.CreatedBy).HasMaxLength(320);
        builder.HasIndex(campaign => new { campaign.ClubId, campaign.Status });
        builder.HasOne(campaign => campaign.Club)
            .WithMany()
            .HasForeignKey(campaign => campaign.ClubId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
