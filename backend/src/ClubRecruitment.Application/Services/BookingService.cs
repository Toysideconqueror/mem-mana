using System.Net;
using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Domain.Entities.Bookings;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Domain.Entities.Slots;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T14: an applicant whose SCREENING PASS was published (ACTIVE invitation) books one interview slot before the
/// deadline. The slot row is locked (SELECT ... FOR UPDATE) before seats are counted, so of two requests for the last
/// seat exactly one succeeds and the other gets 409 SLOT_FULL.
/// T15: changing slot validates the new slot, then cancels the old booking and adds the new one in one transaction
/// (any error keeps the old booking), records BookingHistory and sends email #4 again.
/// Both are idempotent per applicant: the same idempotencyKey replays the first result.
/// </summary>
public sealed class BookingService(
    IAppDbContext db,
    IDatabaseErrors databaseErrors,
    ApplicationService applications,
    StaffApplicationService staffApplications,
    IEmailSender emailSender,
    AppTime appTime,
    TimeProvider timeProvider,
    ILogger<BookingService> logger)
{
    public const string ApplicantActor = "APPLICANT";
    public const string NotInvited = "NOT_INVITED";
    public const string DeadlinePassed = "BOOKING_DEADLINE_PASSED";
    public const string SlotFull = "SLOT_FULL";
    public const string SlotUnavailable = "SLOT_UNAVAILABLE";
    public const string AlreadyBooked = "ALREADY_BOOKED";
    public const string NoActiveBooking = "NO_ACTIVE_BOOKING";
    public const string SameSlot = "SAME_SLOT";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";
    private const string ActiveApplicationIndex = "UX_InterviewBookings_ActiveApplication";
    private const string HistoryKeyIndex = "UX_BookingHistories_ApplicationIdempotencyKey";
    private const int MaxKeyLength = 100;

    public async Task<MySlotsResponse> ListSlotsAsync(string? accessToken, CancellationToken cancellationToken)
    {
        var context = await LoadAsync(accessToken, cancellationToken);
        var now = Now();
        var current = await CurrentBookingAsync(context.ApplicationId, cancellationToken);
        var slots = await db.InterviewSlots.AsNoTracking()
            .Where(s => s.CampaignId == context.CampaignId && s.Status == SlotStatus.Active && s.StartAt > now)
            .OrderBy(s => s.StartAt)
            .ThenBy(s => s.Id)
            .Select(s => new
            {
                s.Id, s.StartAt, s.EndAt, s.Mode, s.Location, s.Capacity,
                Booked = db.InterviewBookings.Count(b => b.SlotId == s.Id && b.Status == BookingStatus.Active)
            })
            .ToListAsync(cancellationToken);

        return new MySlotsResponse(context.Deadline, CanBook(context, now), current?.SlotId,
            slots.Select(s => new AvailableSlotResponse(s.Id, s.StartAt, s.EndAt, s.Mode, s.Location,
                Math.Max(0, s.Capacity - s.Booked), s.Booked >= s.Capacity)).ToList());
    }

    public async Task<MyBookingResponse> BookAsync(string? accessToken, BookSlotRequest request,
        CancellationToken cancellationToken)
    {
        var (slotId, key) = Validate(request.SlotId, "slotId", request.IdempotencyKey);
        var context = await LoadAsync(accessToken, cancellationToken);
        if (await ReplayAsync(context.ApplicationId, key, BookingAction.Booked, slotId) is { } replay)
        {
            return replay;
        }

        try
        {
            EnsureOpen(context);
            if (await CurrentBookingAsync(context.ApplicationId, CancellationToken.None) is { } existing)
            {
                throw ApiException.Conflict(AlreadyBooked, "Bạn đã chọn ca rồi. Hãy dùng chức năng đổi ca.",
                    new { currentSlotId = existing.SlotId });
            }
        }
        catch (ApiException exception) when (exception.StatusCode == 409)
        {
            // A parallel request with this same key may have committed between the replay check above and here
            // (the booking we just saw is its own): replay it instead of refusing the same click.
            if (await ReplayAsync(context.ApplicationId, key, BookingAction.Booked, slotId) is { } replayed)
            {
                return replayed;
            }

            throw;
        }

        var bookingId = Guid.CreateVersion7();
        var now = Now();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken.None);
            var slots = await LockSlotsAsync([slotId]);
            EnsureBookable(slots.GetValueOrDefault(slotId), context, now);
            if (await ReplayAsync(context.ApplicationId, key, BookingAction.Booked, slotId) is { } raced)
            {
                return raced;
            }

            await EnsureSeatAsync(slots[slotId]);
            db.InterviewBookings.Add(new InterviewBooking
            {
                Id = bookingId, ApplicationId = context.ApplicationId, SlotId = slotId, CreatedAt = now
            });
            db.BookingHistories.Add(new BookingHistory
            {
                Id = Guid.CreateVersion7(), ApplicationId = context.ApplicationId, Action = BookingAction.Booked,
                NewSlotId = slotId, BookingId = bookingId, Actor = ApplicantActor, IdempotencyKey = key, CreatedAt = now
            });
            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (DbUpdateException exception) when (databaseErrors.IsUniqueViolation(exception, ActiveApplicationIndex) ||
                                                   databaseErrors.IsUniqueViolation(exception, HistoryKeyIndex))
        {
            // A parallel request of the same applicant won: replay it when it was this same click.
            db.ChangeTracker.Clear();
            return await ReplayAsync(context.ApplicationId, key, BookingAction.Booked, slotId)
                   ?? throw ApiException.Conflict(AlreadyBooked, "Bạn đã chọn ca rồi. Hãy dùng chức năng đổi ca.");
        }

        var booking = (await CurrentBookingAsync(context.ApplicationId, CancellationToken.None))!;
        await SendBookingEmailAsync(context, booking, changed: false);
        return new MyBookingResponse(booking, false);
    }

    public async Task<MyBookingResponse> ChangeAsync(string? accessToken, ChangeSlotRequest request,
        CancellationToken cancellationToken)
    {
        var (newSlotId, key) = Validate(request.NewSlotId, "newSlotId", request.IdempotencyKey);
        var context = await LoadAsync(accessToken, cancellationToken);
        if (await ReplayAsync(context.ApplicationId, key, BookingAction.Changed, newSlotId) is { } replay)
        {
            return replay;
        }

        var now = Now();
        MyBookingSlotResponse current;
        try
        {
            EnsureOpen(context);
            current = await CurrentBookingAsync(context.ApplicationId, CancellationToken.None)
                      ?? throw ApiException.Conflict(NoActiveBooking, "Bạn chưa chọn ca nào để đổi.");
            if (current.SlotId == newSlotId)
            {
                throw ApiException.Conflict(SameSlot, "Bạn đang ở ca này rồi.");
            }

            // Check the new slot first, without touching the current booking.
            var preview = await db.InterviewSlots.AsNoTracking()
                .Where(s => s.Id == newSlotId)
                .Select(s => new LockedSlot(s.Id, s.CampaignId, s.Status, s.StartAt, s.Capacity))
                .FirstOrDefaultAsync(CancellationToken.None);
            EnsureBookable(preview, context, now);
            await EnsureSeatAsync(preview!);
        }
        catch (ApiException exception) when (exception.StatusCode == 409)
        {
            // Same race as in BookAsync: a parallel change with this key may have just moved the booking (SAME_SLOT)
            // or taken the last seat of the new slot itself (SLOT_FULL). Replay it instead of refusing the same click.
            if (await ReplayAsync(context.ApplicationId, key, BookingAction.Changed, newSlotId) is { } replayed)
            {
                return replayed;
            }

            throw;
        }

        var bookingId = Guid.CreateVersion7();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken.None);
            // Both slot rows, in id order: a concurrent change of the same applicant (which also locks the old
            // slot) waits here, and two changes in opposite directions cannot deadlock.
            var slots = await LockSlotsAsync([current.SlotId, newSlotId]);
            if (await ReplayAsync(context.ApplicationId, key, BookingAction.Changed, newSlotId) is { } raced)
            {
                return raced;
            }

            var active = await db.InterviewBookings
                             .Where(b => b.ApplicationId == context.ApplicationId && b.Status == BookingStatus.Active)
                             .Select(b => new { b.Id, b.SlotId })
                             .FirstOrDefaultAsync(CancellationToken.None)
                         ?? throw ApiException.Conflict(NoActiveBooking, "Bạn chưa chọn ca nào để đổi.");
            if (active.SlotId != current.SlotId)
            {
                throw ApiException.Conflict(AlreadyBooked, "Ca của bạn vừa thay đổi, vui lòng tải lại trang.");
            }

            EnsureBookable(slots.GetValueOrDefault(newSlotId), context, now);
            await EnsureSeatAsync(slots[newSlotId]);

            await db.InterviewBookings
                .Where(b => b.Id == active.Id && b.Status == BookingStatus.Active)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(b => b.Status, BookingStatus.Cancelled)
                    .SetProperty(b => b.CancelledBy, ApplicantActor)
                    .SetProperty(b => b.CancelledAt, now), CancellationToken.None);
            db.InterviewBookings.Add(new InterviewBooking
            {
                Id = bookingId, ApplicationId = context.ApplicationId, SlotId = newSlotId, CreatedAt = now
            });
            db.BookingHistories.Add(new BookingHistory
            {
                Id = Guid.CreateVersion7(), ApplicationId = context.ApplicationId, Action = BookingAction.Changed,
                OldSlotId = active.SlotId, NewSlotId = newSlotId, BookingId = bookingId, Actor = ApplicantActor,
                IdempotencyKey = key, CreatedAt = now
            });
            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (DbUpdateException exception) when (databaseErrors.IsUniqueViolation(exception, ActiveApplicationIndex) ||
                                                   databaseErrors.IsUniqueViolation(exception, HistoryKeyIndex))
        {
            db.ChangeTracker.Clear();
            return await ReplayAsync(context.ApplicationId, key, BookingAction.Changed, newSlotId)
                   ?? throw ApiException.Conflict(AlreadyBooked, "Ca của bạn vừa thay đổi, vui lòng tải lại trang.");
        }

        var booking = (await CurrentBookingAsync(context.ApplicationId, CancellationToken.None))!;
        await SendBookingEmailAsync(context, booking, changed: true);
        return new MyBookingResponse(booking, false);
    }

    /// <summary>T15 staff view: every booking event of the application, oldest first.</summary>
    public async Task<List<BookingHistoryResponse>> GetHistoryAsync(Guid applicationId)
    {
        await staffApplications.RequireViewAsync(applicationId);
        return await db.BookingHistories.AsNoTracking()
            .Where(h => h.ApplicationId == applicationId)
            .OrderBy(h => h.CreatedAt)
            .ThenBy(h => h.Id)
            .Select(h => new BookingHistoryResponse(h.Id, h.Action,
                h.OldSlotId, db.InterviewSlots.Where(s => s.Id == h.OldSlotId).Select(s => (DateTime?)s.StartAt).FirstOrDefault(),
                h.NewSlotId, db.InterviewSlots.Where(s => s.Id == h.NewSlotId).Select(s => (DateTime?)s.StartAt).FirstOrDefault(),
                h.Actor, h.CreatedAt))
            .ToListAsync();
    }

    /// <summary>
    /// Staff cancelled a slot (T12): its ACTIVE bookings are cancelled too and logged, so those applicants can pick
    /// another slot before the deadline. Called inside the slot cancel; never deletes.
    /// </summary>
    public async Task CancelBookingsOfSlotAsync(Guid slotId, string cancelledBy, DateTime now)
    {
        var cancelled = await db.InterviewBookings
            .Where(b => b.SlotId == slotId && b.Status == BookingStatus.Active)
            .Select(b => new { b.Id, b.ApplicationId })
            .ToListAsync();
        if (cancelled.Count == 0)
        {
            return;
        }

        await db.InterviewBookings
            .Where(b => b.SlotId == slotId && b.Status == BookingStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(b => b.Status, BookingStatus.Cancelled)
                .SetProperty(b => b.CancelledBy, cancelledBy)
                .SetProperty(b => b.CancelledAt, now));
        db.BookingHistories.AddRange(cancelled.Select(b => new BookingHistory
        {
            Id = Guid.CreateVersion7(), ApplicationId = b.ApplicationId, Action = BookingAction.Cancelled,
            OldSlotId = slotId, Actor = cancelledBy, CreatedAt = now
        }));
        await db.SaveChangesAsync();
    }

    private async Task<MyBookingResponse?> ReplayAsync(Guid applicationId, string key, BookingAction action, Guid slotId)
    {
        var previous = await db.BookingHistories.AsNoTracking()
            .Where(h => h.ApplicationId == applicationId && h.IdempotencyKey == key)
            .Select(h => new { h.Action, h.NewSlotId })
            .FirstOrDefaultAsync(CancellationToken.None);
        if (previous is null)
        {
            return null;
        }

        if (previous.Action != action || previous.NewSlotId != slotId)
        {
            throw ApiException.Conflict(IdempotencyKeyReused, "Mã yêu cầu này đã dùng cho một thao tác khác.");
        }

        var booking = await CurrentBookingAsync(applicationId, CancellationToken.None)
                      ?? throw ApiException.Conflict(NoActiveBooking, "Ca đã đặt trước đó không còn hiệu lực.");
        return new MyBookingResponse(booking, true);
    }

    private Task<MyBookingSlotResponse?> CurrentBookingAsync(Guid applicationId, CancellationToken cancellationToken) =>
        db.InterviewBookings.AsNoTracking()
            .Where(b => b.ApplicationId == applicationId && b.Status == BookingStatus.Active)
            .Select(b => new MyBookingSlotResponse(b.Id, b.SlotId, b.Slot.StartAt, b.Slot.EndAt, b.Slot.Mode,
                b.Slot.Location, b.Slot.MeetUrl))
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<Dictionary<Guid, LockedSlot>> LockSlotsAsync(Guid[] slotIds)
    {
        var rows = await db.Database.SqlQuery<LockedRow>($"""
            SELECT "Id", "CampaignId", "Status", "StartAt", "Capacity"
              FROM "InterviewSlots"
             WHERE "Id" = ANY({slotIds})
             ORDER BY "Id"
               FOR UPDATE
            """).ToListAsync(CancellationToken.None);
        return rows.ToDictionary(row => row.Id, row => new LockedSlot(row.Id, row.CampaignId,
            row.Status == "ACTIVE" ? SlotStatus.Active : SlotStatus.Cancelled, row.StartAt, row.Capacity));
    }

    private async Task EnsureSeatAsync(LockedSlot slot)
    {
        var booked = await db.InterviewBookings.CountAsync(b => b.SlotId == slot.Id && b.Status == BookingStatus.Active,
            CancellationToken.None);
        if (booked >= slot.Capacity)
        {
            throw ApiException.Conflict(SlotFull, "Ca này đã hết chỗ, vui lòng chọn ca khác.");
        }
    }

    private static void EnsureBookable(LockedSlot? slot, BookingContext context, DateTime now)
    {
        if (slot is null || slot.CampaignId != context.CampaignId)
        {
            throw ApiException.NotFound(InterviewSlotService.SlotNotFound, "Không tìm thấy ca phỏng vấn.");
        }

        if (slot.Status != SlotStatus.Active || slot.StartAt <= now)
        {
            throw ApiException.Conflict(SlotUnavailable, "Ca này đã bị hủy hoặc đã bắt đầu.");
        }
    }

    private void EnsureOpen(BookingContext context)
    {
        if (context.CampaignStatus == CampaignStatus.Cancelled)
        {
            throw ApiException.Conflict(InterviewSlotService.CampaignCancelled, "Đợt tuyển đã bị hủy.");
        }

        if (context.InterviewPublished)
        {
            throw ApiException.Conflict(DeadlinePassed, "Vòng phỏng vấn đã có kết quả, không thể đổi ca.");
        }

        if (Now() >= context.Deadline)
        {
            throw ApiException.Conflict(DeadlinePassed, "Đã quá hạn chọn hoặc đổi ca phỏng vấn.",
                new { bookingDeadline = context.Deadline });
        }
    }

    private static bool CanBook(BookingContext context, DateTime now) =>
        context.CampaignStatus != CampaignStatus.Cancelled && !context.InterviewPublished && now < context.Deadline;

    private async Task<BookingContext> LoadAsync(string? accessToken, CancellationToken cancellationToken)
    {
        var applicationId = await applications.ResolveAccessTokenAsync(accessToken, cancellationToken);
        var context = await db.Applications.AsNoTracking()
            .Where(a => a.Id == applicationId)
            .Select(a => new
            {
                a.Id, a.CampaignId, a.Email, a.FullName, CampaignStatus = a.Campaign.Status,
                ClubName = a.Campaign.Club.Name,
                Deadline = db.InterviewInvitations
                    .Where(i => i.ApplicationId == a.Id && i.Status == InvitationStatus.Active &&
                                i.RoundResult.IsPublished && i.RoundResult.Decision == RoundDecision.Pass)
                    .Select(i => (DateTime?)i.BookingDeadline)
                    .FirstOrDefault(),
                InterviewPublished = db.RoundResults.Any(r =>
                    r.ApplicationId == a.Id && r.RoundType == RoundType.Interview && r.IsPublished)
            })
            .SingleAsync(cancellationToken);
        if (context.Deadline is not { } deadline)
        {
            throw ApiException.Forbidden(NotInvited, "Hồ sơ chưa được mời phỏng vấn.");
        }

        return new BookingContext(context.Id, context.CampaignId, context.Email, context.FullName, context.ClubName,
            context.CampaignStatus, deadline, context.InterviewPublished);
    }

    private static (Guid SlotId, string Key) Validate(Guid? slotId, string slotField, string? idempotencyKey)
    {
        var errors = new Dictionary<string, string[]>();
        if (slotId is null || slotId == Guid.Empty)
        {
            errors[slotField] = ["Bắt buộc chọn ca phỏng vấn."];
        }

        var key = idempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > MaxKeyLength)
        {
            errors["idempotencyKey"] = [$"Bắt buộc, tối đa {MaxKeyLength} ký tự."];
        }

        return errors.Count > 0
            ? throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors)
            : (slotId!.Value, key!);
    }

    /// <summary>Email #4. A failure is recorded by EmailDelivery (T19) and never undoes the booking.</summary>
    private async Task SendBookingEmailAsync(BookingContext context, MyBookingSlotResponse booking, bool changed)
    {
        var place = booking.Mode == SlotMode.Online
            ? $"Trực tuyến: <a href=\"{WebUtility.HtmlEncode(booking.MeetUrl)}\">{WebUtility.HtmlEncode(booking.MeetUrl)}</a>"
            : $"Địa điểm: {WebUtility.HtmlEncode(booking.Location)}";
        var message = new EmailMessage(EmailType.BookingConfirmed,
            $"booking:{booking.BookingId}:{(changed ? "changed" : "confirmed")}",
            context.Email,
            $"[{context.ClubName}] {(changed ? "Đã đổi" : "Xác nhận")} ca phỏng vấn",
            $"<p>Chào {WebUtility.HtmlEncode(context.FullName)},</p>" +
            $"<p>{(changed ? "Bạn đã đổi sang ca phỏng vấn mới" : "Bạn đã chọn ca phỏng vấn")} của " +
            $"{WebUtility.HtmlEncode(context.ClubName)}:</p>" +
            $"<p>Thời gian: {appTime.Format(booking.StartAt)} – {appTime.Format(booking.EndAt)}<br>{place}</p>" +
            $"<p>Bạn có thể đổi ca trước {appTime.Format(context.Deadline)} bằng liên kết tra cứu riêng của mình.</p>",
            context.ApplicationId);
        try
        {
            await emailSender.SendAsync(message, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Booking {BookingId} saved but the confirmation email failed", booking.BookingId);
        }
    }

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private sealed record BookingContext(
        Guid ApplicationId, Guid CampaignId, string Email, string FullName, string ClubName,
        CampaignStatus CampaignStatus, DateTime Deadline, bool InterviewPublished);

    private sealed record LockedSlot(Guid Id, Guid CampaignId, SlotStatus Status, DateTime StartAt, int Capacity);

    private sealed class LockedRow
    {
        public Guid Id { get; init; }
        public Guid CampaignId { get; init; }
        public string Status { get; init; } = string.Empty;
        public DateTime StartAt { get; init; }
        public int Capacity { get; init; }
    }
}
