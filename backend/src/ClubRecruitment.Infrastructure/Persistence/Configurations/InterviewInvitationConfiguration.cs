using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Screening;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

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
