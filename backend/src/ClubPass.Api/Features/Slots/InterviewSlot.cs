using ClubPass.Api.Features.Campaigns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClubPass.Api.Features.Slots;

// Schema first (T12): Hưng's T14 booking locks these rows. The slot API is the next PR.

/// <summary>Stored and returned as IN_PERSON, ONLINE.</summary>
public enum SlotMode
{
    InPerson,
    Online
}

/// <summary>Stored and returned as ACTIVE, CANCELLED.</summary>
public enum SlotStatus
{
    Active,
    Cancelled
}

/// <summary>
/// An INTERVIEW-round time slot of a campaign. Never deleted: cancelling sets Status = CANCELLED.
/// Capacity is the number of applicants; bookings (T14) count against it under a row lock.
/// </summary>
public sealed class InterviewSlot
{
    public Guid Id { get; set; }
    public Guid CampaignId { get; set; }
    public RecruitmentCampaign Campaign { get; set; } = null!;
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public int Capacity { get; set; }
    public SlotMode Mode { get; set; }

    /// <summary>Room or address; required when IN_PERSON.</summary>
    public string? Location { get; set; }

    /// <summary>Google Meet link typed by staff; required when ONLINE.</summary>
    public string? MeetUrl { get; set; }

    public string? Note { get; set; }
    public SlotStatus Status { get; set; } = SlotStatus.Active;
    public required string CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
}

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
