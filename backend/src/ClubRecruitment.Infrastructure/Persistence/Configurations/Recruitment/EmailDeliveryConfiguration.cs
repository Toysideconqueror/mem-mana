using ClubRecruitment.Domain.Entities.Recruitment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Recruitment;

public sealed class EmailDeliveryConfiguration : IEntityTypeConfiguration<EmailDelivery>
{
    public void Configure(EntityTypeBuilder<EmailDelivery> builder)
    {
        builder.ToTable("email_deliveries");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.RecipientEmail).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Subject).HasMaxLength(300).IsRequired();
        builder.Property(x => x.SafeBodyTemplate).HasMaxLength(4000).IsRequired();

        builder.Property(x => x.TemplateType)
            .HasConversion<string>()
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.DeduplicationKey)
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(x => x.LastError)
            .HasMaxLength(1000);

        builder.HasOne(x => x.Club)
            .WithMany()
            .HasForeignKey(x => x.ClubId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Application)
            .WithMany()
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.DeduplicationKey)
            .IsUnique();

        builder.HasIndex(x => new { x.ClubId, x.Status, x.CreatedAtUtc });
    }
}
