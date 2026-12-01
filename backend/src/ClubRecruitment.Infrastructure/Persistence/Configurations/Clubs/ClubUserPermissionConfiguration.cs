using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Clubs;

public sealed class ClubUserPermissionConfiguration : IEntityTypeConfiguration<ClubUserPermission>
{
    public void Configure(EntityTypeBuilder<ClubUserPermission> builder)
    {
        builder.ToTable("club_user_permissions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Email)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.NormalizedEmail)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.Role)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasOne(x => x.Club)
            .WithMany()
            .HasForeignKey(x => x.ClubId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.GrantedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.RevokedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.NormalizedEmail, x.Status });

        builder.HasIndex(x => new { x.ClubId, x.NormalizedEmail, x.Role })
            .IsUnique()
            .HasFilter("\"Status\" = 'ACTIVE'");
    }
}
