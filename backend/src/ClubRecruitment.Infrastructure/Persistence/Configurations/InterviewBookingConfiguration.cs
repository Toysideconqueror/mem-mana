using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class InterviewBookingConfiguration : IEntityTypeConfiguration<InterviewBooking>
{
    public void Configure(EntityTypeBuilder<InterviewBooking> builder)
    {
        builder.ToTable("InterviewBookings", table =>
            table.HasCheckConstraint("CK_InterviewBookings_CancelAudit",
                "(\"Status\" = 'ACTIVE' AND \"CancelledAt\" IS NULL AND \"CancelledBy\" IS NULL) OR " +
                "(\"Status\" = 'CANCELLED' AND \"CancelledAt\" IS NOT NULL AND \"CancelledBy\" IS NOT NULL)"));
        builder.HasKey(booking => booking.Id);
        builder.Property(booking => booking.CancelledBy).HasMaxLength(320);

        // One ACTIVE booking per application: a double click or a race can never hold two seats.
        builder.HasIndex(booking => booking.ApplicationId)
            .IsUnique()
            .HasFilter("\"Status\" = 'ACTIVE'")
            .HasDatabaseName("UX_InterviewBookings_ActiveApplication");
        // Seat counting under the slot row lock.
        builder.HasIndex(booking => new { booking.SlotId, booking.Status });

        builder.HasOne(booking => booking.Application)
            .WithMany()
            .HasForeignKey(booking => booking.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(booking => booking.Slot)
            .WithMany()
            .HasForeignKey(booking => booking.SlotId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
