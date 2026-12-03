using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class EmailDeliveryConfiguration : IEntityTypeConfiguration<EmailDelivery>
{
    public void Configure(EntityTypeBuilder<EmailDelivery> builder)
    {
        builder.ToTable("EmailDeliveries", table =>
        {
            table.HasCheckConstraint("CK_EmailDeliveries_AttemptCount", "\"AttemptCount\" >= 1");
            table.HasCheckConstraint("CK_EmailDeliveries_SentAt", "(\"Status\" = 'SENT') = (\"SentAt\" IS NOT NULL)");
        });
        builder.HasKey(delivery => delivery.Id);
        builder.Property(delivery => delivery.IdempotencyKey).HasMaxLength(200);
        builder.Property(delivery => delivery.ToEmail).HasMaxLength(320);
        builder.Property(delivery => delivery.Subject).HasMaxLength(300);
        builder.Property(delivery => delivery.LastError).HasMaxLength(1000);
        // Same business event → same key: the second send (or a parallel one) finds the row and sends nothing.
        builder.HasIndex(delivery => delivery.IdempotencyKey).IsUnique()
            .HasDatabaseName("UX_EmailDeliveries_IdempotencyKey");
        builder.HasIndex(delivery => new { delivery.ClubId, delivery.CreatedAt });
        builder.HasOne(delivery => delivery.Application)
            .WithMany()
            .HasForeignKey(delivery => delivery.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(delivery => delivery.Club)
            .WithMany()
            .HasForeignKey(delivery => delivery.ClubId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
