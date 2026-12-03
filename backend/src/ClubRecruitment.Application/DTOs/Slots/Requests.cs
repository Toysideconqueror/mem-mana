using ClubRecruitment.Domain.Entities.Slots;

namespace ClubRecruitment.Application.DTOs.Slots;

/// <summary>
/// Body of POST /api/campaigns/{id}/slots and PUT /api/slots/{id} (full replace). Times must carry an offset.
/// Mode is IN_PERSON (needs location) or ONLINE (needs an https Meet link); the other field is dropped.
/// </summary>
public sealed record SlotRequest(
    DateTime? StartAt,
    DateTime? EndAt,
    int? Capacity,
    string? Mode,
    string? Location,
    string? MeetUrl,
    string? Note);
