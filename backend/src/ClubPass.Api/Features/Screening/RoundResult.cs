using ClubPass.Api.Features.Applications;
using ClubPass.Api.Features.Campaigns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Screening;

// Schema first (T10/T11). Shared by both rounds: SCREENING (Duy, T10/T11) and INTERVIEW (Hưng, T18).

/// <summary>Stored and returned as PENDING, PASS, FAIL.</summary>
public enum RoundDecision
{
    Pending,
    Pass,
    Fail
}

/// <summary>
/// The decision of one round for one application. Internal until published: applicants only ever see a
/// published PASS/FAIL, never the note. Never deleted; edits after publishing are logged in RoundResultHistory.
/// </summary>
public sealed class RoundResult
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public RoundType RoundType { get; set; }
    public RoundDecision Decision { get; set; } = RoundDecision.Pending;

    /// <summary>Internal staff note. Never returned to applicants.</summary>
    public string? Note { get; set; }

    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? PublishedAt { get; set; }
    public string? PublishedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>One change of a published decision (T18: CLUB_MANAGER only, reason required).</summary>
public sealed class RoundResultHistory
{
    public Guid Id { get; set; }
    public Guid RoundResultId { get; set; }
    public RoundResult RoundResult { get; set; } = null!;
    public RoundDecision OldDecision { get; set; }
    public RoundDecision NewDecision { get; set; }
    public required string Reason { get; set; }
    public required string ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
}

public sealed class RoundResultConfiguration : IEntityTypeConfiguration<RoundResult>
{
    public void Configure(EntityTypeBuilder<RoundResult> builder)
    {
        builder.ToTable("RoundResults", table =>
        {
            // Published means: who and when are known, and the decision is final (not PENDING).
            table.HasCheckConstraint("CK_RoundResults_Publication",
                "(NOT \"IsPublished\" AND \"PublishedAt\" IS NULL AND \"PublishedBy\" IS NULL) OR " +
                "(\"IsPublished\" AND \"PublishedAt\" IS NOT NULL AND \"PublishedBy\" IS NOT NULL " +
                "AND \"Decision\" <> 'PENDING')");
            table.HasCheckConstraint("CK_RoundResults_Decided",
                "(\"DecidedAt\" IS NULL) = (\"DecidedBy\" IS NULL)");
        });
        builder.HasKey(result => result.Id);
        builder.Property(result => result.Note).HasMaxLength(2000);
        builder.Property(result => result.DecidedBy).HasMaxLength(320);
        builder.Property(result => result.PublishedBy).HasMaxLength(320);
        // One result per application and round: parallel saves update the same row instead of adding one.
        builder.HasIndex(result => new { result.ApplicationId, result.RoundType }).IsUnique();
        builder.HasOne(result => result.Application)
            .WithMany()
            .HasForeignKey(result => result.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RoundResultHistoryConfiguration : IEntityTypeConfiguration<RoundResultHistory>
{
    public void Configure(EntityTypeBuilder<RoundResultHistory> builder)
    {
        builder.ToTable("RoundResultHistories", table =>
        {
            table.HasCheckConstraint("CK_RoundResultHistories_Reason", "btrim(\"Reason\") <> ''");
            table.HasCheckConstraint("CK_RoundResultHistories_Changed", "\"OldDecision\" <> \"NewDecision\"");
        });
        builder.HasKey(history => history.Id);
        builder.Property(history => history.Reason).HasMaxLength(1000);
        builder.Property(history => history.ChangedBy).HasMaxLength(320);
        builder.HasIndex(history => new { history.RoundResultId, history.ChangedAt });
        builder.HasOne(history => history.RoundResult)
            .WithMany()
            .HasForeignKey(history => history.RoundResultId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
