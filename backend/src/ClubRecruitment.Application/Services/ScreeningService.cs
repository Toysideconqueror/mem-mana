using ClubRecruitment.Domain.Entities.Email;
using System.Net;
using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Screening;
using ClubRecruitment.Application.DTOs.StaffPermissions;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T10: CLUB_MANAGER or RECRUITER records the internal SCREENING decision of an application.
/// T11: CLUB_MANAGER publishes the round: decisions become visible, PASS gets an InterviewInvitation,
/// everyone published by this call gets email #2 (invitation) or #3 (not passed).
/// </summary>
public sealed class ScreeningService(
    IAppDbContext db,
    ClubAccessService access,
    IEmailSender emailSender,
    AppTime appTime,
    TimeProvider timeProvider,
    IConfiguration configuration,
    ILogger<ScreeningService> logger)
{
    public const string ApplicationNotFound = "APPLICATION_NOT_FOUND";
    public const string AlreadyPublished = "SCREENING_ALREADY_PUBLISHED";
    public const string Incomplete = "SCREENING_INCOMPLETE";
    public const int MaxNoteLength = 2000;

    public async Task<ScreeningResultResponse> SaveResultAsync(Guid applicationId, SaveScreeningResultRequest request)
    {
        var target = await db.Applications.AsNoTracking()
                         .Where(a => a.Id == applicationId)
                         .Select(a => new { a.Campaign.ClubId, a.Campaign.Status })
                         .FirstOrDefaultAsync()
                     ?? throw ApiException.NotFound(ApplicationNotFound, "Không tìm thấy hồ sơ.");
        var decidedBy = await access.RequireClubRoleAsync(target.ClubId, StaffRole.ClubManager, StaffRole.Recruiter);
        EnsureNotCancelled(target.Status);

        var errors = new Dictionary<string, string[]>();
        if (request.Decision is not ("PENDING" or "PASS" or "FAIL"))
        {
            errors["decision"] = ["Kết quả phải là PENDING, PASS hoặc FAIL."];
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > MaxNoteLength })
        {
            errors["note"] = [$"Ghi chú tối đa {MaxNoteLength} ký tự."];
        }

        if (errors.Count > 0)
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors);
        }

        // One atomic upsert: parallel saves update the single row, and a published result is never changed.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var written = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "RoundResults" ("Id", "ApplicationId", "RoundType", "Decision", "Note", "DecidedBy", "DecidedAt",
                                        "IsPublished", "CreatedAt", "UpdatedAt")
            VALUES ({Guid.CreateVersion7()}, {applicationId}, 'SCREENING', {request.Decision}, {note}, {decidedBy}, {now},
                    FALSE, {now}, {now})
            ON CONFLICT ("ApplicationId", "RoundType") DO UPDATE
               SET "Decision" = EXCLUDED."Decision", "Note" = EXCLUDED."Note", "DecidedBy" = EXCLUDED."DecidedBy",
                   "DecidedAt" = EXCLUDED."DecidedAt", "UpdatedAt" = EXCLUDED."UpdatedAt"
             WHERE NOT "RoundResults"."IsPublished"
            """);
        if (written == 0)
        {
            throw ApiException.Conflict(AlreadyPublished, "Kết quả vòng hồ sơ đã công bố, không thể sửa.");
        }

        return await db.RoundResults.AsNoTracking()
            .Where(r => r.ApplicationId == applicationId && r.RoundType == RoundType.Screening)
            .Select(r => new ScreeningResultResponse(
                r.ApplicationId, r.Decision, r.Note, r.DecidedBy, r.DecidedAt, r.IsPublished, r.PublishedAt))
            .SingleAsync();
    }

    /// <summary>
    /// All-or-nothing and idempotent: refused while any application of the campaign has no PASS/FAIL; otherwise
    /// publishes every not-yet-published decision and invites each PASS once. Parallel calls are safe without a
    /// lock: the UPDATE only takes rows still unpublished and each PASS has one invitation (unique index).
    /// Emails go out after the commit; a failed email never undoes a decision.
    /// </summary>
    public async Task<ScreeningPublishResponse> PublishAsync(Guid campaignId, PublishScreeningRequest request,
        CancellationToken cancellationToken)
    {
        var campaign = await db.RecruitmentCampaigns.AsNoTracking()
                           .Where(c => c.Id == campaignId)
                           .Select(c => new { c.ClubId, c.Status, ClubName = c.Club.Name })
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw ApiException.NotFound(ApplicationService.CampaignNotFound, "Không tìm thấy đợt tuyển.");
        var publishedBy = await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        EnsureNotCancelled(campaign.Status);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (request.BookingDeadline is not { } deadline || deadline <= now)
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]> { ["bookingDeadline"] = ["Hạn chọn ca phải ở tương lai."] });
        }

        List<PublishedRow> published;
        int invitations;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var undecided = await db.Applications.CountAsync(a => a.CampaignId == campaignId &&
                !db.RoundResults.Any(r => r.ApplicationId == a.Id &&
                                          r.RoundType == RoundType.Screening &&
                                          r.Decision != RoundDecision.Pending), cancellationToken);
            if (undecided > 0)
            {
                throw ApiException.Conflict(Incomplete, "Còn hồ sơ chưa có kết quả PASS/FAIL.",
                    new { undecidedCount = undecided });
            }

            published = await db.Database.SqlQuery<PublishedRow>($"""
                UPDATE "RoundResults" AS r
                   SET "IsPublished" = TRUE, "PublishedAt" = {now}, "PublishedBy" = {publishedBy}, "UpdatedAt" = {now}
                  FROM "Applications" AS a
                 WHERE r."ApplicationId" = a."Id" AND a."CampaignId" = {campaignId} AND r."RoundType" = 'SCREENING'
                   AND NOT r."IsPublished" AND r."Decision" <> 'PENDING'
                RETURNING a."Id" AS "ApplicationId", a."Email", a."FullName", r."Decision"
                """).ToListAsync(cancellationToken);

            // The unique index on ApplicationId makes this safe to repeat: each PASS is invited once.
            invitations = await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "InterviewInvitations" ("Id", "ApplicationId", "RoundResultId", "BookingDeadline", "Status",
                                                    "CreatedBy", "CreatedAt")
                SELECT gen_random_uuid(), r."ApplicationId", r."Id", {deadline}, 'ACTIVE', {publishedBy}, {now}
                  FROM "RoundResults" AS r JOIN "Applications" AS a ON a."Id" = r."ApplicationId"
                 WHERE a."CampaignId" = {campaignId} AND r."RoundType" = 'SCREENING' AND r."IsPublished"
                   AND r."Decision" = 'PASS'
                ON CONFLICT DO NOTHING
                """, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        foreach (var row in published)
        {
            // Not the request's token: once committed, a client disconnect must not drop the emails.
            await SendResultEmailAsync(row, campaign.ClubName, deadline, CancellationToken.None);
        }

        var passCount = published.Count(row => row.Decision == "PASS");
        return new ScreeningPublishResponse(published.Count, passCount, published.Count - passCount, invitations);
    }

    /// <summary>Email #2 (PASS, invited to book) or #3 (FAIL). Never includes the internal note.</summary>
    private async Task SendResultEmailAsync(PublishedRow row, string clubName, DateTime deadline,
        CancellationToken cancellationToken)
    {
        var name = WebUtility.HtmlEncode(row.FullName);
        var club = WebUtility.HtmlEncode(clubName);
        // Only the token hash is stored, so the email points to the status link the applicant already received.
        var statusPage = $"{(configuration["App:PublicWebUrl"] ?? "http://localhost:3000").TrimEnd('/')}/status";
        var message = row.Decision == "PASS"
            ? new EmailMessage(EmailType.InterviewInvitation, $"application:{row.ApplicationId}:screening:invitation",
                row.Email, $"[{clubName}] Bạn đã qua vòng hồ sơ — mời chọn ca phỏng vấn",
                $"<p>Chào {name},</p><p>Chúc mừng! Bạn đã qua vòng hồ sơ của {club}.</p>" +
                $"<p>Vui lòng chọn ca phỏng vấn trước {appTime.Format(deadline)} bằng liên kết tra cứu riêng " +
                $"trong email xác nhận nộp hồ sơ (trang {statusPage}).</p>", row.ApplicationId)
            : new EmailMessage(EmailType.ScreeningFailed, $"application:{row.ApplicationId}:screening:failed",
                row.Email, $"[{clubName}] Kết quả vòng hồ sơ",
                $"<p>Chào {name},</p><p>Cảm ơn bạn đã ứng tuyển {club}. Rất tiếc hồ sơ của bạn chưa phù hợp " +
                "ở đợt này. Hẹn gặp lại bạn ở các đợt tuyển sau.</p>", row.ApplicationId);

        try
        {
            await emailSender.SendAsync(message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Screening result of application {ApplicationId} published but the email failed",
                row.ApplicationId);
        }
    }

    private static void EnsureNotCancelled(CampaignStatus status)
    {
        if (status == CampaignStatus.Cancelled)
        {
            throw ApiException.Conflict(InterviewSlotService.CampaignCancelled, "Đợt tuyển đã bị hủy.");
        }
    }

    private sealed class PublishedRow
    {
        public Guid ApplicationId { get; init; }
        public string Email { get; init; } = string.Empty;
        public string FullName { get; init; } = string.Empty;
        public string Decision { get; init; } = string.Empty;
    }
}
