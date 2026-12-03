using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.EmailDeliveries;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T19: the <see cref="IEmailSender"/> every feature uses. Each business email is one EmailDelivery row (unique
/// IdempotencyKey): inserting the row claims the send, so a repeated or parallel send of the same event sends
/// nothing. The provider result is stored as SENT or FAILED and never thrown back, so an email failure cannot
/// undo an application, a result or a booking. CLUB_MANAGER retries FAILED emails; a retry claims FAILED → SENDING
/// conditionally, so it is sent at most once at a time and never after it succeeded.
/// </summary>
public sealed class EmailDeliveryService(
    IAppDbContext db,
    IDatabaseErrors databaseErrors,
    ClubAccessService access,
    IEmailTransport transport,
    IEmailContentProtector protector,
    TimeProvider timeProvider,
    ILogger<EmailDeliveryService> logger) : IEmailSender
{
    public const string NotFound = "EMAIL_DELIVERY_NOT_FOUND";
    public const string AlreadySent = "EMAIL_ALREADY_SENT";
    public const string InProgress = "EMAIL_DELIVERY_IN_PROGRESS";
    public const string ContentUnavailable = "EMAIL_CONTENT_UNAVAILABLE";
    private const string KeyIndex = "UX_EmailDeliveries_IdempotencyKey";
    private const int ListLimit = 200;

    /// <summary>
    /// Records and sends one email. The caller's token is not used once the row exists: a client disconnect must
    /// not leave a delivery half done.
    /// </summary>
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var clubId = message.ApplicationId is { } applicationId
            ? await db.Applications.AsNoTracking()
                .Where(a => a.Id == applicationId)
                .Select(a => (Guid?)a.Campaign.ClubId)
                .FirstOrDefaultAsync(CancellationToken.None)
            : null;
        var now = Now();
        var delivery = new EmailDelivery
        {
            Id = Guid.CreateVersion7(),
            Type = message.Type,
            IdempotencyKey = message.IdempotencyKey,
            ToEmail = message.To,
            Subject = Truncate(message.Subject, 300),
            ProtectedBody = protector.Protect(message.HtmlBody),
            Status = EmailDeliveryStatus.Sending,
            AttemptCount = 1,
            ApplicationId = clubId is null ? null : message.ApplicationId,
            ClubId = clubId,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.EmailDeliveries.Add(delivery);
        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (DbUpdateException exception) when (databaseErrors.IsUniqueViolation(exception, KeyIndex))
        {
            logger.LogInformation("Email {Type} key {IdempotencyKey} already recorded, not sent again",
                message.Type, message.IdempotencyKey);
            return;
        }
        finally
        {
            db.Entry(delivery).State = EntityState.Detached;
        }

        await DeliverAsync(delivery.Id, message);
    }

    public async Task<List<EmailDeliveryResponse>> ListAsync(Guid clubId, EmailDeliveryStatus? status, EmailType? type)
    {
        if (!await db.Clubs.AnyAsync(c => c.Id == clubId))
        {
            throw ApiException.NotFound(ClubService.ClubNotFound, "Không tìm thấy câu lạc bộ.");
        }

        await access.RequireClubRoleAsync(clubId, StaffRole.ClubManager, StaffRole.Recruiter);

        var query = db.EmailDeliveries.AsNoTracking().Where(d => d.ClubId == clubId);
        if (status is not null)
        {
            query = query.Where(d => d.Status == status);
        }

        if (type is not null)
        {
            query = query.Where(d => d.Type == type);
        }

        return await Project(query.OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.Id).Take(ListLimit))
            .ToListAsync();
    }

    /// <summary>Sends a FAILED email again with the same key and content. Returns the new state (SENT or FAILED).</summary>
    public async Task<EmailDeliveryResponse> RetryAsync(Guid deliveryId)
    {
        var delivery = await db.EmailDeliveries.AsNoTracking().FirstOrDefaultAsync(d => d.Id == deliveryId)
                       ?? throw ApiException.NotFound(NotFound, "Không tìm thấy email.");
        if (delivery.ClubId is { } clubId)
        {
            await access.RequireClubRoleAsync(clubId, StaffRole.ClubManager);
        }
        else
        {
            access.RequireSystemAdmin();
        }

        // Report SENT / SENDING before trying to decrypt: a changed key must not hide "already sent".
        EnsureFailed(delivery.Status);
        var body = protector.Unprotect(delivery.ProtectedBody)
                   ?? throw ApiException.Conflict(ContentUnavailable,
                       "Không đọc lại được nội dung email này (khóa mã hóa đã đổi), không thể gửi lại.");

        var claimed = await db.EmailDeliveries
            .Where(d => d.Id == deliveryId && d.Status == EmailDeliveryStatus.Failed)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(d => d.Status, EmailDeliveryStatus.Sending)
                .SetProperty(d => d.AttemptCount, d => d.AttemptCount + 1)
                .SetProperty(d => d.UpdatedAt, Now()));
        if (claimed == 0)
        {
            // Not FAILED (any more): already sent, or another retry is sending it right now.
            EnsureFailed(await db.EmailDeliveries.Where(d => d.Id == deliveryId).Select(d => d.Status).SingleAsync());
            throw ApiException.Conflict(InProgress, "Email này đang được gửi.");
        }

        await DeliverAsync(deliveryId, new EmailMessage(delivery.Type, delivery.IdempotencyKey, delivery.ToEmail,
            delivery.Subject, body, delivery.ApplicationId));
        return await Project(db.EmailDeliveries.AsNoTracking().Where(d => d.Id == deliveryId)).SingleAsync();
    }

    /// <summary>Calls the provider for a row this call has claimed (SENDING) and stores the outcome.</summary>
    private async Task DeliverAsync(Guid deliveryId, EmailMessage message)
    {
        string? error = null;
        try
        {
            await transport.SendAsync(message, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Type and key only: the body can hold a private link.
            logger.LogWarning(ex, "Email {Type} key {IdempotencyKey} failed", message.Type, message.IdempotencyKey);
            error = Truncate($"{ex.GetType().Name}: {ex.Message}", 1000);
        }

        var now = Now();
        var query = db.EmailDeliveries.Where(d => d.Id == deliveryId && d.Status == EmailDeliveryStatus.Sending);
        if (error is null)
        {
            await query.ExecuteUpdateAsync(setters => setters
                .SetProperty(d => d.Status, EmailDeliveryStatus.Sent)
                .SetProperty(d => d.SentAt, now)
                .SetProperty(d => d.LastError, (string?)null)
                .SetProperty(d => d.UpdatedAt, now), CancellationToken.None);
        }
        else
        {
            await query.ExecuteUpdateAsync(setters => setters
                .SetProperty(d => d.Status, EmailDeliveryStatus.Failed)
                .SetProperty(d => d.LastError, error)
                .SetProperty(d => d.UpdatedAt, now), CancellationToken.None);
        }
    }

    private static void EnsureFailed(EmailDeliveryStatus status)
    {
        if (status == EmailDeliveryStatus.Sent)
        {
            throw ApiException.Conflict(AlreadySent, "Email đã được gửi thành công, không gửi lại.");
        }

        if (status == EmailDeliveryStatus.Sending)
        {
            throw ApiException.Conflict(InProgress, "Email này đang được gửi.");
        }
    }

    private static IQueryable<EmailDeliveryResponse> Project(IQueryable<EmailDelivery> query) =>
        query.Select(d => new EmailDeliveryResponse(d.Id, d.Type, d.IdempotencyKey, d.ToEmail, d.Subject, d.Status,
            d.AttemptCount, d.LastError, d.ApplicationId, d.CreatedAt, d.UpdatedAt, d.SentAt));

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;
}
