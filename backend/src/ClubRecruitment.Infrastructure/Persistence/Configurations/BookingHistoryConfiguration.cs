using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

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
