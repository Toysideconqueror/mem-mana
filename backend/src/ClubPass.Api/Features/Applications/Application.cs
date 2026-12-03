using ClubPass.Api.Features.Campaigns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Applications;

/// <summary>
/// One applicant's form for one campaign: exactly the 7 SRS fields plus the consent record.
/// Applicants have no account. Never hard-deleted. Round decisions live in RoundResult (T10).
/// </summary>
public sealed class Application
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign Campaign { get; set; } = null!;

    public required string FullName { get; set; }
    /// <summary>Stored trimmed and upper-cased; unique per campaign.</summary>
    public required string StudentId { get; set; }
    public required string Major { get; set; }
    public required string Semester { get; set; }
    /// <summary>Stored normalized (trimmed, lower-case).</summary>
    public required string Email { get; set; }
    public required string PhoneNumber { get; set; }
    public required string FacebookUrl { get; set; }

    /// <summary>Version of the consent sentence the applicant accepted, e.g. "2026-12-v1".</summary>
    public required string ConsentVersion { get; set; }
    /// <summary>Exact sentence shown, with the club name filled in.</summary>
    public required string ConsentText { get; set; }
    public DateTime ConsentedAt { get; set; }

    public DateTime SubmittedAt { get; set; }
}

public sealed class ApplicationConfiguration : IEntityTypeConfiguration<Application>
{
    public void Configure(EntityTypeBuilder<Application> builder)
    {
        builder.ToTable("Applications");
        builder.HasKey(application => application.Id);
        builder.Property(application => application.FullName).HasMaxLength(150);
        builder.Property(application => application.StudentId).HasMaxLength(20);
        builder.Property(application => application.Major).HasMaxLength(150);
        builder.Property(application => application.Semester).HasMaxLength(20);
        builder.Property(application => application.Email).HasMaxLength(320);
        builder.Property(application => application.PhoneNumber).HasMaxLength(20);
        builder.Property(application => application.FacebookUrl).HasMaxLength(500);
        builder.Property(application => application.ConsentVersion).HasMaxLength(50);
        builder.Property(application => application.ConsentText).HasMaxLength(500);

        // One application per student per campaign (DUPLICATE_STUDENT_ID), enforced by the database too.
        builder.HasIndex(application => new { application.CampaignId, application.StudentId }).IsUnique();
        builder.HasIndex(application => new { application.CampaignId, application.SubmittedAt });

        builder.HasOne(application => application.Campaign)
            .WithMany()
            .HasForeignKey(application => application.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
