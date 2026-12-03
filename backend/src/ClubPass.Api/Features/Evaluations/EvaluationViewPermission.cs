using ClubPass.Api.Features.Campaigns;
using ClubPass.Api.Features.StaffPermissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Evaluations;

/// <summary>
/// T17: a CLUB_MANAGER lets one RECRUITER read the interview evaluations (and the round-2 summary) of one
/// campaign. This table exists only because InterviewAssignment cannot express a recruiter's read access
/// (recruiters are not assigned to slots). Revoking keeps the row; the grant also stops working as soon as the
/// recruiter's club permission is revoked.
/// </summary>
public sealed class EvaluationViewPermission
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign Campaign { get; set; } = null!;

    /// <summary>The RECRUITER club permission this grant is for.</summary>
    public Guid PermissionId { get; set; }
    public ClubUserPermission Permission { get; set; } = null!;

    public PermissionStatus Status { get; set; } = PermissionStatus.Active;
    public required string GrantedBy { get; set; }
    public DateTime GrantedAt { get; set; }
    public string? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
}

public sealed class EvaluationViewPermissionConfiguration : IEntityTypeConfiguration<EvaluationViewPermission>
{
    public void Configure(EntityTypeBuilder<EvaluationViewPermission> builder)
    {
        builder.ToTable("EvaluationViewPermissions", table =>
            table.HasCheckConstraint("CK_EvaluationViewPermissions_RevokeAudit",
                "(\"Status\" = 'ACTIVE' AND \"RevokedAt\" IS NULL AND \"RevokedBy\" IS NULL) OR " +
                "(\"Status\" = 'REVOKED' AND \"RevokedAt\" IS NOT NULL AND \"RevokedBy\" IS NOT NULL)"));
        builder.HasKey(grant => grant.Id);
        builder.Property(grant => grant.GrantedBy).HasMaxLength(320);
        builder.Property(grant => grant.RevokedBy).HasMaxLength(320);
        builder.HasIndex(grant => new { grant.CampaignId, grant.PermissionId })
            .IsUnique()
            .HasFilter("\"Status\" = 'ACTIVE'")
            .HasDatabaseName("UX_EvaluationViewPermissions_ActiveGrant");
        builder.HasOne(grant => grant.Campaign)
            .WithMany()
            .HasForeignKey(grant => grant.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(grant => grant.Permission)
            .WithMany()
            .HasForeignKey(grant => grant.PermissionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
