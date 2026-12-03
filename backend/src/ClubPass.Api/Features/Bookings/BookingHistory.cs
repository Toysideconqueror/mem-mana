using ClubPass.Api.Features.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Bookings;

/// <summary>Stored and returned as BOOKED, CHANGED, CANCELLED.</summary>
public enum BookingAction
{
    Booked,
    Changed,
    Cancelled
}

/// <summary>
/// T15: every booking event of an application (old slot, new slot, when, who). The applicant's idempotencyKey is
/// unique per application, so pressing the button twice replays the first result instead of acting again.
/// </summary>
public sealed class BookingHistory
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public BookingAction Action { get; set; }
    public Guid? OldSlotId { get; set; }
    public Guid? NewSlotId { get; set; }
    /// <summary>The ACTIVE booking after this event (null when the event cancelled it).</summary>
    public Guid? BookingId { get; set; }
    /// <summary>"APPLICANT" or the staff email.</summary>
    public required string Actor { get; set; }
    /// <summary>Sent by the applicant's browser; null for staff actions.</summary>
    public string? IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class BookingHistoryConfiguration : IEntityTypeConfiguration<BookingHistory>
{
    public void Configure(EntityTypeBuilder<BookingHistory> builder)
    {
        builder.ToTable("BookingHistories");
        builder.HasKey(history => history.Id);
        builder.Property(history => history.Actor).HasMaxLength(320);
        builder.Property(history => history.IdempotencyKey).HasMaxLength(100);
        builder.HasIndex(history => new { history.ApplicationId, history.IdempotencyKey })
            .IsUnique()
            .HasFilter("\"IdempotencyKey\" IS NOT NULL")
            .HasDatabaseName("UX_BookingHistories_ApplicationIdempotencyKey");
        builder.HasIndex(history => new { history.ApplicationId, history.CreatedAt });
        builder.HasOne(history => history.Application)
            .WithMany()
            .HasForeignKey(history => history.ApplicationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
