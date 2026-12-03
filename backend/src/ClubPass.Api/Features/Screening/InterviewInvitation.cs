using ClubPass.Api.Features.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Screening;

// Schema first (T11): Hưng's T14 booking only lets an application book while it has an ACTIVE invitation
// and BookingDeadline has not passed.

/// <summary>Stored and returned as ACTIVE, REVOKED.</summary>
public enum InvitationStatus
{
    Active,
    Revoked
}

/// <summary>
/// Created by T11 when a SCREENING PASS is published: the application may book an interview slot until
/// BookingDeadline. One per application (publishing again does not add another). Revoked, never deleted.
/// </summary>
public sealed class InterviewInvitation
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;

    /// <summary>The published SCREENING PASS this invitation comes from.</summary>
    public Guid RoundResultId { get; set; }
    public RoundResult RoundResult { get; set; } = null!;

    public DateTime BookingDeadline { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.Active;
    public required string CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
}

public sealed class InterviewInvitationConfiguration : IEntityTypeConfiguration<InterviewInvitation>
{
    public void Configure(EntityTypeBuilder<InterviewInvitation> builder)
    {
        builder.ToTable("InterviewInvitations", table =>
        {
            table.HasCheckConstraint("CK_InterviewInvitations_DeadlineAfterCreated", "\"BookingDeadline\" > \"CreatedAt\"");
            table.HasCheckConstraint("CK_InterviewInvitations_RevokeAudit",
                "(\"Status\" = 'ACTIVE' AND \"RevokedAt\" IS NULL AND \"RevokedBy\" IS NULL) OR " +
                "(\"Status\" = 'REVOKED' AND \"RevokedAt\" IS NOT NULL AND \"RevokedBy\" IS NOT NULL)");
        });
        builder.HasKey(invitation => invitation.Id);
        builder.Property(invitation => invitation.CreatedBy).HasMaxLength(320);
        builder.Property(invitation => invitation.RevokedBy).HasMaxLength(320);
        // One invitation per application: a repeated or parallel publish cannot invite twice.
        builder.HasIndex(invitation => invitation.ApplicationId).IsUnique();
        builder.HasIndex(invitation => invitation.RoundResultId).IsUnique();
        builder.HasOne(invitation => invitation.Application)
            .WithMany()
            .HasForeignKey(invitation => invitation.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(invitation => invitation.RoundResult)
            .WithMany()
            .HasForeignKey(invitation => invitation.RoundResultId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
