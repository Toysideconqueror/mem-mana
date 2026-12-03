using ClubPass.Api.Features.Applications;
using ClubPass.Api.Features.Slots;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Bookings;

/// <summary>Stored and returned as ACTIVE, CANCELLED.</summary>
public enum BookingStatus
{
    Active,
    Cancelled
}

/// <summary>
/// T14: the interview slot an invited applicant picked. At most one ACTIVE booking per application (unique index);
/// a change (T15) cancels the old row and adds a new one in the same transaction. Never deleted.
/// </summary>
public sealed class InterviewBooking
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public Guid SlotId { get; set; }
    public InterviewSlot Slot { get; set; } = null!;
    public BookingStatus Status { get; set; } = BookingStatus.Active;
    public DateTime CreatedAt { get; set; }
    /// <summary>"APPLICANT" when the applicant changed slot, else the staff email that cancelled the slot.</summary>
    public string? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
}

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
