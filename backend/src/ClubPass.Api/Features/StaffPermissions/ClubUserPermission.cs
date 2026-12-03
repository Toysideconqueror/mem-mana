using ClubPass.Api.Features.Clubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.StaffPermissions;

// Schema first (T4): Hưng's T5 sign-in and /api/me read this table. The grant/revoke API is the next PR.

/// <summary>Club-scoped staff role, stored and returned as CLUB_MANAGER, RECRUITER, INTERVIEWER.</summary>
public enum StaffRole
{
    ClubManager,
    Recruiter,
    Interviewer
}

public enum PermissionStatus
{
    Active,
    Revoked
}

/// <summary>
/// One role of one Gmail address in one club. Keyed by email, not by account: a staff member is granted
/// before their first sign-in creates the account. Revoking keeps the row (audit), it is never deleted.
/// </summary>
public sealed class ClubUserPermission
{
    public Guid Id { get; set; }
    public Guid ClubId { get; set; }
    public Club Club { get; set; } = null!;

    /// <summary>Normalized (trimmed, lowercase ASCII) Gmail address, the same form as the JWT email claim.</summary>
    public required string Email { get; set; }

    public StaffRole Role { get; set; }
    public PermissionStatus Status { get; set; } = PermissionStatus.Active;
    public required string GrantedBy { get; set; }
    public DateTime GrantedAt { get; set; }
    public string? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
}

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
