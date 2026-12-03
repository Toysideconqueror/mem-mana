using System.Net;
using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.InterviewResults;
using ClubRecruitment.Domain.Entities.Bookings;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T18: round-2 summary built only from evaluations the caller may read (T17 rule), the INTERVIEW decision in the
/// shared RoundResult table (never decided automatically from scores), publishing with email #5, and changes after
/// publishing (CLUB_MANAGER only, reason required, logged in RoundResultHistory).
/// </summary>
public sealed class InterviewResultService(
    IAppDbContext db,
    ClubAccessService access,
    EvaluationAccess evaluationAccess,
    EvaluationService evaluations,
    StaffApplicationService staffApplications,
    IEmailSender emailSender,
    TimeProvider timeProvider,
    ILogger<InterviewResultService> logger)
{
    public const string NotInInterviewRound = "NOT_IN_INTERVIEW_ROUND";
    public const string AlreadyPublished = "INTERVIEW_ALREADY_PUBLISHED";
    public const string Incomplete = "INTERVIEW_INCOMPLETE";
    public const string ChangeForbidden = "RESULT_CHANGE_FORBIDDEN";
    public const int MaxNoteLength = 2000;
    public const int MaxReasonLength = 1000;

    public async Task<InterviewSummaryResponse> SummaryAsync(Guid campaignId)
    {
        var campaign = await FindCampaignAsync(campaignId);
        var caller = await access.RequireClubCallerAsync(campaign.ClubId, StaffRole.ClubManager, StaffRole.Recruiter);
        if (!await evaluationAccess.CanReadAllAsync(caller, campaignId))
        {
            throw EvaluationAccess.Forbidden();
        }

        var criteria = await evaluations.CriteriaQuery(campaignId).ToListAsync();
        var applicants = await db.Applications.AsNoTracking()
            .Where(a => a.CampaignId == campaignId &&
                        db.InterviewInvitations.Any(i => i.ApplicationId == a.Id && i.Status == InvitationStatus.Active))
            .OrderBy(a => a.SubmittedAt).ThenBy(a => a.Id)
            .Select(a => new
            {
                a.Id, a.FullName, a.StudentId, a.Email,
                Booking = db.InterviewBookings.Where(b => b.ApplicationId == a.Id && b.Status == BookingStatus.Active)
                    .Select(b => new { b.SlotId, b.Slot.StartAt }).FirstOrDefault(),
                Result = db.RoundResults.Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Interview)
                    .Select(r => new { r.Decision, r.Note, r.IsPublished }).FirstOrDefault()
            })
            .ToListAsync();
        var applicationIds = applicants.Select(a => a.Id).ToList();
        var evaluationRows = await db.InterviewEvaluations.AsNoTracking()
            .Where(e => applicationIds.Contains(e.ApplicationId))
            .Select(e => new
            {
                e.ApplicationId, e.Status,
                Scores = e.Details.Select(d => new { d.CriterionId, d.Score }).ToList()
            })
            .ToListAsync();

        var rows = applicants.Select(a =>
        {
            var submitted = evaluationRows
                .Where(e => e.ApplicationId == a.Id && e.Status == EvaluationStatus.Submitted).ToList();
            var averages = criteria.Select(c =>
            {
                var scores = submitted.SelectMany(e => e.Scores).Where(s => s.CriterionId == c.Id)
                    .Select(s => (double)s.Score).ToList();
                return new CriterionAverageResponse(c.Id, scores.Count > 0 ? Math.Round(scores.Average(), 2) : null);
            }).ToList();
            double? total = submitted.Count > 0
                ? Math.Round(submitted.Average(e => e.Scores.Sum(s => (double)s.Score)), 2)
                : null;
            return new InterviewSummaryRowResponse(a.Id, a.FullName, a.StudentId, a.Email, a.Booking?.SlotId,
                a.Booking?.StartAt, submitted.Count,
                evaluationRows.Count(e => e.ApplicationId == a.Id && e.Status == EvaluationStatus.Draft),
                total, averages, a.Result?.Decision, a.Result?.Note, a.Result?.IsPublished ?? false);
        }).ToList();
        return new InterviewSummaryResponse(criteria, rows);
    }

    public async Task<InterviewResultResponse> SaveAsync(Guid applicationId, SaveInterviewResultRequest request)
    {
        var target = await db.Applications.AsNoTracking()
                         .Where(a => a.Id == applicationId)
                         .Select(a => new
                         {
                             a.Campaign.ClubId, a.Campaign.Status, ClubName = a.Campaign.Club.Name, a.Email, a.FullName,
                             Invited = db.InterviewInvitations.Any(i =>
                                 i.ApplicationId == a.Id && i.Status == InvitationStatus.Active)
                         })
                         .FirstOrDefaultAsync()
                     ?? throw ApiException.NotFound(StaffApplicationService.ApplicationNotFound, "Không tìm thấy hồ sơ.");
        var caller = await access.RequireClubCallerAsync(target.ClubId, StaffRole.ClubManager, StaffRole.Recruiter);
        if (target.Status == CampaignStatus.Cancelled)
        {
            throw ApiException.Conflict(InterviewSlotService.CampaignCancelled, "Đợt tuyển đã bị hủy.");
        }

        if (!target.Invited)
        {
            throw ApiException.Conflict(NotInInterviewRound, "Hồ sơ chưa được mời vào vòng phỏng vấn.");
        }

        var (decision, note, reason) = Validate(request);
        var published = await db.RoundResults.AnyAsync(r =>
            r.ApplicationId == applicationId && r.RoundType == RoundType.Interview && r.IsPublished);
        var now = Now();
        if (!published)
        {
            // Same atomic upsert as round 1: a published row is never touched here.
            var written = await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "RoundResults" ("Id", "ApplicationId", "RoundType", "Decision", "Note", "DecidedBy",
                                            "DecidedAt", "IsPublished", "CreatedAt", "UpdatedAt")
                VALUES ({Guid.CreateVersion7()}, {applicationId}, 'INTERVIEW', {decision}, {note}, {caller.Email}, {now},
                        FALSE, {now}, {now})
                ON CONFLICT ("ApplicationId", "RoundType") DO UPDATE
                   SET "Decision" = EXCLUDED."Decision", "Note" = EXCLUDED."Note", "DecidedBy" = EXCLUDED."DecidedBy",
                       "DecidedAt" = EXCLUDED."DecidedAt", "UpdatedAt" = EXCLUDED."UpdatedAt"
                 WHERE NOT "RoundResults"."IsPublished"
                """);
            if (written == 0)
            {
                throw ApiException.Conflict(AlreadyPublished, "Kết quả vừa được công bố, vui lòng tải lại.");
            }

            return await GetAsync(applicationId);
        }

        if (!caller.IsManager)
        {
            throw ApiException.Forbidden(ChangeForbidden, "Chỉ CLUB_MANAGER được sửa kết quả đã công bố.");
        }

        var errors = new Dictionary<string, string[]>();
        if (reason is null)
        {
            errors["reason"] = ["Bắt buộc nhập lý do khi sửa kết quả đã công bố."];
        }

        if (decision == "PENDING")
        {
            errors["decision"] = ["Kết quả đã công bố chỉ có thể là PASS hoặc FAIL."];
        }

        if (errors.Count > 0)
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors);
        }

        Guid? historyId = null;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var result = await db.RoundResults
                .FromSql($"""
                    SELECT * FROM "RoundResults"
                     WHERE "ApplicationId" = {applicationId} AND "RoundType" = 'INTERVIEW' FOR UPDATE
                    """)
                .SingleAsync();
            var newDecision = Enum.Parse<RoundDecision>(decision, ignoreCase: true);
            if (result.Decision != newDecision)
            {
                var history = new RoundResultHistory
                {
                    Id = Guid.CreateVersion7(), RoundResultId = result.Id, OldDecision = result.Decision,
                    NewDecision = newDecision, Reason = reason!, ChangedBy = caller.Email, ChangedAt = now
                };
                db.RoundResultHistories.Add(history);
                historyId = history.Id;
                result.Decision = newDecision;
                result.DecidedBy = caller.Email;
                result.DecidedAt = now;
            }

            result.Note = note;
            result.UpdatedAt = now;
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        if (historyId is { } changeId)
        {
            await SendResultEmailAsync(new ResultRow
            {
                ApplicationId = applicationId, Email = target.Email, FullName = target.FullName, Decision = decision
            }, target.ClubName, $"application:{applicationId}:interview:result:{changeId}", changed: true);
        }

        return await GetAsync(applicationId);
    }

    /// <summary>
    /// CLUB_MANAGER only. All-or-nothing and idempotent like round 1: refused while an invited applicant has no
    /// PASS/FAIL; publishes every unpublished decision; emails #5 go out after the commit.
    /// </summary>
    public async Task<InterviewPublishResponse> PublishAsync(Guid campaignId)
    {
        var campaign = await FindCampaignAsync(campaignId);
        var publishedBy = await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        if (campaign.Status == CampaignStatus.Cancelled)
        {
            throw ApiException.Conflict(InterviewSlotService.CampaignCancelled, "Đợt tuyển đã bị hủy.");
        }

        var now = Now();
        List<ResultRow> published;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var undecided = await db.Applications.CountAsync(a => a.CampaignId == campaignId &&
                db.InterviewInvitations.Any(i => i.ApplicationId == a.Id && i.Status == InvitationStatus.Active) &&
                !db.RoundResults.Any(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Interview &&
                                          r.Decision != RoundDecision.Pending));
            if (undecided > 0)
            {
                throw ApiException.Conflict(Incomplete, "Còn ứng viên vòng phỏng vấn chưa có kết quả PASS/FAIL.",
                    new { undecidedCount = undecided });
            }

            published = await db.Database.SqlQuery<ResultRow>($"""
                UPDATE "RoundResults" AS r
                   SET "IsPublished" = TRUE, "PublishedAt" = {now}, "PublishedBy" = {publishedBy}, "UpdatedAt" = {now}
                  FROM "Applications" AS a
                 WHERE r."ApplicationId" = a."Id" AND a."CampaignId" = {campaignId} AND r."RoundType" = 'INTERVIEW'
                   AND NOT r."IsPublished" AND r."Decision" <> 'PENDING'
                RETURNING a."Id" AS "ApplicationId", a."Email", a."FullName", r."Decision"
                """).ToListAsync();
            await transaction.CommitAsync();
        }

        foreach (var row in published)
        {
            await SendResultEmailAsync(row, campaign.ClubName, $"application:{row.ApplicationId}:interview:result",
                changed: false);
        }

        var passCount = published.Count(row => row.Decision == "PASS");
        return new InterviewPublishResponse(published.Count, passCount, published.Count - passCount);
    }

    /// <summary>CLUB_MANAGER and RECRUITER: changes made to published results of both rounds.</summary>
    public async Task<List<ResultHistoryResponse>> HistoryAsync(Guid applicationId)
    {
        var caller = await staffApplications.RequireViewAsync(applicationId);
        if (!caller.SeesAllApplications)
        {
            throw ApiException.Forbidden(StaffApplicationService.ApplicationForbidden,
                "Chỉ CLUB_MANAGER và RECRUITER xem được lịch sử sửa kết quả.");
        }

        return await db.RoundResultHistories.AsNoTracking()
            .Where(h => h.RoundResult.ApplicationId == applicationId)
            .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
            .Select(h => new ResultHistoryResponse(h.Id, h.RoundResult.RoundType, h.OldDecision, h.NewDecision,
                h.Reason, h.ChangedBy, h.ChangedAt))
            .ToListAsync();
    }

    private static (string Decision, string? Note, string? Reason) Validate(SaveInterviewResultRequest request)
    {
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

        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason is { Length: > MaxReasonLength })
        {
            errors["reason"] = [$"Lý do tối đa {MaxReasonLength} ký tự."];
        }

        return errors.Count > 0
            ? throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors)
            : (request.Decision!, note, reason);
    }

    /// <summary>Email #5. Never includes scores, comments or the internal note.</summary>
    private async Task SendResultEmailAsync(ResultRow row, string clubName, string idempotencyKey, bool changed)
    {
        var name = WebUtility.HtmlEncode(row.FullName);
        var club = WebUtility.HtmlEncode(clubName);
        var intro = changed ? "<p>Kết quả vòng phỏng vấn của bạn vừa được cập nhật.</p>" : string.Empty;
        var body = row.Decision == "PASS"
            ? $"<p>Chào {name},</p>{intro}<p>Chúc mừng! Bạn đã trúng tuyển {club}. CLB sẽ liên hệ với bạn về các bước tiếp theo.</p>"
            : $"<p>Chào {name},</p>{intro}<p>Cảm ơn bạn đã tham gia phỏng vấn {club}. Rất tiếc bạn chưa phù hợp ở đợt " +
              "này. Hẹn gặp lại bạn ở các đợt tuyển sau.</p>";
        var message = new EmailMessage(EmailType.FinalResult, idempotencyKey, row.Email,
            $"[{clubName}] {(changed ? "Cập nhật kết quả" : "Kết quả")} vòng phỏng vấn", body, row.ApplicationId);
        try
        {
            // Not the request's token: once committed, a client disconnect must not drop the email.
            await emailSender.SendAsync(message, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Interview result of application {ApplicationId} saved but the email failed",
                row.ApplicationId);
        }
    }

    private Task<InterviewResultResponse> GetAsync(Guid applicationId) =>
        db.RoundResults.AsNoTracking()
            .Where(r => r.ApplicationId == applicationId && r.RoundType == RoundType.Interview)
            .Select(r => new InterviewResultResponse(r.ApplicationId, r.Decision, r.Note, r.DecidedBy, r.DecidedAt,
                r.IsPublished, r.PublishedAt))
            .SingleAsync();

    private async Task<CampaignInfo> FindCampaignAsync(Guid campaignId) =>
        await db.RecruitmentCampaigns.AsNoTracking()
            .Where(c => c.Id == campaignId)
            .Select(c => new CampaignInfo(c.ClubId, c.Status, c.Club.Name))
            .FirstOrDefaultAsync()
        ?? throw ApiException.NotFound(ApplicationService.CampaignNotFound, "Không tìm thấy đợt tuyển.");

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private sealed record CampaignInfo(Guid ClubId, CampaignStatus Status, string ClubName);

    private sealed class ResultRow
    {
        public Guid ApplicationId { get; init; }
        public string Email { get; init; } = string.Empty;
        public string FullName { get; init; } = string.Empty;
        public string Decision { get; init; } = string.Empty;
    }
}
