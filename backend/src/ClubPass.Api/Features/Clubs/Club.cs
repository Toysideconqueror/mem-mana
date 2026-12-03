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
    public static readonly Guid MediaClubId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid CodingClubId = Guid.Parse("11111111-1111-1111-1111-111111111102");

    public void Configure(EntityTypeBuilder<Club> builder)
    {
        builder.ToTable("Clubs");
        builder.HasKey(club => club.Id);
        builder.Property(club => club.Slug).HasMaxLength(80);
        builder.HasIndex(club => club.Slug).IsUnique();
        builder.Property(club => club.Name).HasMaxLength(150);
        builder.Property(club => club.Description).HasMaxLength(2000);
        builder.Property(club => club.LogoUrl).HasMaxLength(500);

        var seededAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        builder.HasData(
            new Club
            {
                Id = MediaClubId,
                Slug = "clb-truyen-thong",
                Name = "CLB Truyền thông",
                Description = "Câu lạc bộ truyền thông và sáng tạo nội dung.",
                CreatedAt = seededAt
            },
            new Club
            {
                Id = CodingClubId,
                Slug = "clb-lap-trinh",
                Name = "CLB Lập trình",
                Description = "Câu lạc bộ lập trình và phát triển phần mềm.",
                CreatedAt = seededAt
            });
    }
}
