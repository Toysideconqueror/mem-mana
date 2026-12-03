using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Clubs;

public sealed class Club
{
    public Guid Id { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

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
