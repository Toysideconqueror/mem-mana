using ClubRecruitment.Domain.Entities.Slots;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubRecruitment.Infrastructure.Persistence.Configurations;

public sealed class InterviewSlotConfiguration : IEntityTypeConfiguration<InterviewSlot>
{
    public void Configure(EntityTypeBuilder<InterviewSlot> builder)
    {
        builder.ToTable("InterviewSlots", table =>
        {
            table.HasCheckConstraint("CK_InterviewSlots_StartBeforeEnd", "\"StartAt\" < \"EndAt\"");
            table.HasCheckConstraint("CK_InterviewSlots_CapacityPositive", "\"Capacity\" > 0");
            table.HasCheckConstraint("CK_InterviewSlots_ModeDetails",
                "(\"Mode\" = 'IN_PERSON' AND \"Location\" IS NOT NULL AND btrim(\"Location\") <> '') OR " +
                "(\"Mode\" = 'ONLINE' AND \"MeetUrl\" IS NOT NULL AND \"MeetUrl\" LIKE 'https://%')");
            table.HasCheckConstraint("CK_InterviewSlots_CancelAudit",
                "(\"Status\" = 'ACTIVE' AND \"CancelledAt\" IS NULL AND \"CancelledBy\" IS NULL) OR " +
                "(\"Status\" = 'CANCELLED' AND \"CancelledAt\" IS NOT NULL AND \"CancelledBy\" IS NOT NULL)");
        });
        builder.HasKey(slot => slot.Id);
        builder.Property(slot => slot.Location).HasMaxLength(300);
        builder.Property(slot => slot.MeetUrl).HasMaxLength(500);
        builder.Property(slot => slot.Note).HasMaxLength(1000);
        builder.Property(slot => slot.CreatedBy).HasMaxLength(320);
        builder.Property(slot => slot.CancelledBy).HasMaxLength(320);
        builder.HasIndex(slot => new { slot.CampaignId, slot.Status, slot.StartAt });
        builder.HasOne(slot => slot.Campaign)
            .WithMany()
            .HasForeignKey(slot => slot.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
