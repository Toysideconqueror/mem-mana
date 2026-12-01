using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations.Interviews;

public sealed class ClubCalendarConfigConfiguration : IEntityTypeConfiguration<ClubCalendarConfig>
{
    public void Configure(EntityTypeBuilder<ClubCalendarConfig> builder)
    {
        builder.ToTable("club_calendar_configs");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.GoogleCalendarId).HasMaxLength(256).IsRequired();
        builder.Property(x => x.ManualDefaultMeetingLink).HasMaxLength(500);

        builder.HasOne(x => x.Club)
            .WithMany()
            .HasForeignKey(x => x.ClubId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.ClubId)
            .IsUnique();
    }
}

public sealed class CalendarSyncEventConfiguration : IEntityTypeConfiguration<CalendarSyncEvent>
{
    public void Configure(EntityTypeBuilder<CalendarSyncEvent> builder)
    {
        builder.ToTable("calendar_sync_events");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.DeduplicationKey).HasMaxLength(150).IsRequired();
        builder.Property(x => x.ExternalEventId).HasMaxLength(256);
        builder.Property(x => x.MeetLink).HasMaxLength(500);
        builder.Property(x => x.LastError).HasMaxLength(1000);

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.HasOne(x => x.Club)
            .WithMany()
            .HasForeignKey(x => x.ClubId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Slot)
            .WithMany()
            .HasForeignKey(x => x.SlotId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.SlotId).IsUnique();
        builder.HasIndex(x => x.DeduplicationKey).IsUnique();
        builder.HasIndex(x => new { x.ClubId, x.Status });
    }
}
