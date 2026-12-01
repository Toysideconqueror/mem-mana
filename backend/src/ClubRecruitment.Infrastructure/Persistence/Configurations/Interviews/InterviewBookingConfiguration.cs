using ClubRecruitment.Domain.Entities.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Interviews;

public sealed class InterviewBookingConfiguration : IEntityTypeConfiguration<InterviewBooking>
{
    public void Configure(EntityTypeBuilder<InterviewBooking> builder)
    {
        builder.ToTable("interview_bookings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.AttendanceStatus)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.LastIdempotencyKey)
            .HasMaxLength(128);

        builder.HasOne(x => x.Application)
            .WithMany()
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Slot)
            .WithMany()
            .HasForeignKey(x => x.SlotId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ApplicationId)
            .IsUnique()
            .HasFilter("\"Status\" = 'ACTIVE'");

        builder.HasIndex(x => new { x.SlotId, x.Status });
    }
}
