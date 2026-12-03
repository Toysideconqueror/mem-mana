using ClubRecruitment.Domain.Entities.Clubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class ClubConfiguration : IEntityTypeConfiguration<Club>
{
    public void Configure(EntityTypeBuilder<Club> builder)
    {
        builder.ToTable("Clubs");
        builder.HasKey(club => club.Id);
        builder.Property(club => club.Slug).HasMaxLength(80);
        builder.HasIndex(club => club.Slug).IsUnique();
        builder.Property(club => club.Name).HasMaxLength(150);
        builder.Property(club => club.Description).HasMaxLength(2000);
        builder.Property(club => club.LogoUrl).HasMaxLength(500);
    }
}
