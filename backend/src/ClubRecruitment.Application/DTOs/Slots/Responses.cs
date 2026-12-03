using ClubRecruitment.Domain.Entities.Slots;

namespace ClubRecruitment.Application.DTOs.Slots;

/// <summary>Staff view of a slot. Mode: IN_PERSON, ONLINE; status: ACTIVE, CANCELLED.</summary>
public sealed record SlotResponse(
    Guid Id,
    Guid CampaignId,
    DateTime StartAt,
    DateTime EndAt,
    int Capacity,
    SlotMode Mode,
    string? Location,
    string? MeetUrl,
    string? Note,
    SlotStatus Status,
    string CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? CancelledBy,
    DateTime? CancelledAt)
{
    public static SlotResponse From(InterviewSlot slot) => new(
        slot.Id, slot.CampaignId, slot.StartAt, slot.EndAt, slot.Capacity, slot.Mode, slot.Location, slot.MeetUrl,
        slot.Note, slot.Status, slot.CreatedBy, slot.CreatedAt, slot.UpdatedAt, slot.CancelledBy, slot.CancelledAt);
}
