using ClubPass.Api.Features.Slots;
using ClubPass.Api.Features.StaffPermissions;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace ClubPass.Api.Features.Assignments;

// Schema first (T13): Hưng's T16/T17 (evaluations) and the T8 interviewer filter read these rows.

/// <summary>Stored and returned as ACTIVE, CANCELLED.</summary>
public enum AssignmentStatus
{
    Active,
    Cancelled
}

/// <summary>
/// An INTERVIEWER assigned to an interview slot, through their club permission. Email is copied from the
/// permission so time conflicts are checked per person across clubs. Never deleted: cancel sets CANCELLED.
/// </summary>
public sealed class InterviewAssignment
{
    public Guid Id { get; set; }
    public Guid SlotId { get; set; }
    public InterviewSlot Slot { get; set; } = null!;
    public Guid PermissionId { get; set; }
    public ClubUserPermission Permission { get; set; } = null!;

    /// <summary>Normalized email of the interviewer (same as the permission's).</summary>
    public required string InterviewerEmail { get; set; }

    public AssignmentStatus Status { get; set; } = AssignmentStatus.Active;
    public required string AssignedBy { get; set; }
    public DateTime AssignedAt { get; set; }
    public string? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
}


public sealed class InterviewAssignmentConfiguration : IEntityTypeConfiguration<InterviewAssignment>
{
    public void Configure(EntityTypeBuilder<InterviewAssignment> builder)
    {
        builder.ToTable("InterviewAssignments", table =>
        {
            table.HasCheckConstraint("CK_InterviewAssignments_Email",
                "\"InterviewerEmail\" ~ '^[!-?A-~]+@[!-?A-~]+$' AND \"InterviewerEmail\" = lower(\"InterviewerEmail\")");
            table.HasCheckConstraint("CK_InterviewAssignments_CancelAudit",
                "(\"Status\" = 'ACTIVE' AND \"CancelledAt\" IS NULL AND \"CancelledBy\" IS NULL) OR " +
                "(\"Status\" = 'CANCELLED' AND \"CancelledAt\" IS NOT NULL AND \"CancelledBy\" IS NOT NULL)");
        });
        builder.HasKey(assignment => assignment.Id);
        builder.Property(assignment => assignment.InterviewerEmail).HasMaxLength(320);
        builder.Property(assignment => assignment.AssignedBy).HasMaxLength(320);
        builder.Property(assignment => assignment.CancelledBy).HasMaxLength(320);

        // One ACTIVE assignment per person per slot; cancelled rows stay as history.
        builder.HasIndex(assignment => new { assignment.SlotId, assignment.InterviewerEmail })
            .IsUnique()
            .HasFilter("\"Status\" = 'ACTIVE'")
            .HasDatabaseName("UX_InterviewAssignments_ActiveSlotInterviewer");
        // Time-conflict checks and GET /api/me/schedule look up a person's active assignments.
        builder.HasIndex(assignment => new { assignment.InterviewerEmail, assignment.Status });
        builder.HasIndex(assignment => assignment.PermissionId);

        builder.HasOne(assignment => assignment.Slot)
            .WithMany()
            .HasForeignKey(assignment => assignment.SlotId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(assignment => assignment.Permission)
            .WithMany()
            .HasForeignKey(assignment => assignment.PermissionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
