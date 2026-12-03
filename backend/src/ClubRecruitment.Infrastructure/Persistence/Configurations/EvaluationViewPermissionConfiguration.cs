using ClubRecruitment.Domain.Entities.Evaluations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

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
