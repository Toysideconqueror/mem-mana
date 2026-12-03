namespace ClubRecruitment.Application.DTOs.Bookings;

/// <summary>
/// POST /api/public/my-application/booking. <paramref name="IdempotencyKey"/> is generated once per click by the
/// browser (e.g. a UUID): sending the same key again returns the first result instead of booking twice.
/// </summary>
public sealed record BookSlotRequest(Guid? SlotId, string? IdempotencyKey);

/// <summary>POST /api/public/my-application/booking/change. Same idempotency rule as booking.</summary>
public sealed record ChangeSlotRequest(Guid? NewSlotId, string? IdempotencyKey);
