using ClubRecruitment.Domain.Entities.Assignments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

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
