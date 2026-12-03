using ClubPass.Api.Features.Clubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Campaigns;

// Schema only (created early in P0 so nobody waits on it). The campaign API is T6 (Duy).

public enum CampaignStatus
{
    Draft,
    Published,
    Closed,
    Cancelled
}

public enum RoundType
{
    Screening,
    Interview
}

public sealed class RecruitmentCampaign
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Club Club { get; set; } = null!;
    public required string Title { get; set; }
    public string? Description { get; set; }
    public CampaignStatus Status { get; set; } = CampaignStatus.Draft;
    public DateTime OpenAt { get; set; }
    public DateTime CloseAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<CampaignRound> Rounds { get; set; } = [];
}

/// <summary>Every campaign has exactly two rounds: SCREENING (order 1) and INTERVIEW (order 2).</summary>
public sealed class CampaignRound
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign Campaign { get; set; } = null!;
    public RoundType RoundType { get; set; }
    public int Order { get; set; }
    public required string Name { get; set; }
}

public sealed class RecruitmentCampaignConfiguration : IEntityTypeConfiguration<RecruitmentCampaign>
{
    public static readonly Guid SeedCampaignId = Guid.Parse("22222222-2222-2222-2222-222222222201");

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

        var seededAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        builder.HasData(new RecruitmentCampaign
        {
            Id = SeedCampaignId,
            ClubId = ClubConfiguration.MediaClubId,
            Title = "Tuyển thành viên CLB Truyền thông 2026",
            Description = "Vòng 1 xét hồ sơ, vòng 2 phỏng vấn.",
            Status = CampaignStatus.Published,
            OpenAt = seededAt,
            CloseAt = new DateTime(2027, 3, 31, 16, 59, 59, DateTimeKind.Utc),
            CreatedAt = seededAt,
            UpdatedAt = seededAt
        });
    }
}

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

        builder.HasData(
            new CampaignRound
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222211"),
                CampaignId = RecruitmentCampaignConfiguration.SeedCampaignId,
                RoundType = RoundType.Screening,
                Order = 1,
                Name = "Vòng 1: Xét hồ sơ"
            },
            new CampaignRound
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222212"),
                CampaignId = RecruitmentCampaignConfiguration.SeedCampaignId,
                RoundType = RoundType.Interview,
                Order = 2,
                Name = "Vòng 2: Phỏng vấn"
            });
    }
}
