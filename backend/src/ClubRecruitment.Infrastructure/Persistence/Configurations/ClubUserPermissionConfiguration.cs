using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class ClubUserPermissionConfiguration : IEntityTypeConfiguration<ClubUserPermission>
{
    public void Configure(EntityTypeBuilder<ClubUserPermission> builder)
    {
        builder.ToTable("ClubUserPermissions", table =>
        {
            // Printable ASCII without '@' on both sides of exactly one '@', already lowercase: no whitespace,
            // no Unicode look-alikes, so an email in a grant always equals the normalized JWT email claim.
            table.HasCheckConstraint("CK_ClubUserPermissions_Email",
                "\"Email\" ~ '^[!-?A-~]+@[!-?A-~]+$' AND \"Email\" = lower(\"Email\")");
            table.HasCheckConstraint("CK_ClubUserPermissions_RevokeAudit",
                "(\"Status\" = 'ACTIVE' AND \"RevokedAt\" IS NULL AND \"RevokedBy\" IS NULL) OR " +
                "(\"Status\" = 'REVOKED' AND \"RevokedAt\" IS NOT NULL AND \"RevokedBy\" IS NOT NULL)");
        });
        builder.HasKey(permission => permission.Id);
        builder.Property(permission => permission.Email).HasMaxLength(320);
        builder.Property(permission => permission.GrantedBy).HasMaxLength(320);
        builder.Property(permission => permission.RevokedBy).HasMaxLength(320);

        // At most one ACTIVE grant per club, email and role; revoked rows stay as history.
        builder.HasIndex(permission => new { permission.ClubId, permission.Email, permission.Role })
            .IsUnique()
            .HasFilter("\"Status\" = 'ACTIVE'")
            .HasDatabaseName("UX_ClubUserPermissions_ActiveGrant");
        // Sign-in, /api/me and every access check look up the caller's active grants by email.
        builder.HasIndex(permission => new { permission.Email, permission.Status });
        builder.HasIndex(permission => new { permission.ClubId, permission.Status });

        builder.HasOne(permission => permission.Club)
            .WithMany()
            .HasForeignKey(permission => permission.ClubId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
