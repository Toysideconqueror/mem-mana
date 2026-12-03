using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Bookings;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T17 read rule, shared by every API that reads evaluations or their aggregates (evaluations list, T18 summary):
/// CLUB_MANAGER reads all SUBMITTED evaluations of their club; a RECRUITER only with an ACTIVE
/// EvaluationViewPermission for the campaign (through a still ACTIVE recruiter permission); an INTERVIEWER only
/// their own. Rights are read from the database on every call.
/// </summary>
public sealed class EvaluationAccess(IAppDbContext db)
{
    public const string EvaluationForbidden = "EVALUATION_FORBIDDEN";

    public async Task<bool> CanReadAllAsync(ClubCaller caller, Guid campaignId) =>
        caller.IsManager ||
        (caller.IsRecruiter && await db.EvaluationViewPermissions.AnyAsync(grant =>
            grant.CampaignId == campaignId && grant.Status == PermissionStatus.Active &&
            grant.Permission.Status == PermissionStatus.Active && grant.Permission.Role == StaffRole.Recruiter &&
            grant.Permission.Email == caller.Email));

    public static ApiException Forbidden() =>
        ApiException.Forbidden(EvaluationForbidden, "Bạn không có quyền xem hoặc sửa phiếu đánh giá này.");
}

/// <summary>
/// T16: criteria (CLUB_MANAGER / RECRUITER configure, every club staff reads) and evaluations (an INTERVIEWER
/// writes one per applicant booked in a slot they are ACTIVELY assigned to; DRAFT until submitted; only the author
/// edits). T17: reading evaluations and managing recruiter view grants.
/// </summary>
public sealed class EvaluationService(
    IAppDbContext db,
    IDatabaseErrors databaseErrors,
    ClubAccessService access,
    EvaluationAccess evaluationAccess,
    StaffApplicationService staffApplications,
    TimeProvider timeProvider)
{
    public const string CriterionNotFound = "CRITERION_NOT_FOUND";
    public const string CriterionInUse = "CRITERION_IN_USE";
    public const string EvaluationNotFound = "EVALUATION_NOT_FOUND";
    public const string EvaluationExists = "EVALUATION_EXISTS";
    public const string EvaluationSubmitted = "EVALUATION_SUBMITTED";
    public const string EvaluationIncomplete = "EVALUATION_INCOMPLETE";
    public const string InterviewPublished = "INTERVIEW_ALREADY_PUBLISHED";
    public const string ViewerExists = "EVALUATION_VIEWER_EXISTS";
    public const string ViewerNotFound = "EVALUATION_VIEWER_NOT_FOUND";
    public const int MaxCommentLength = 4000;
    public const int MaxScoreCommentLength = 1000;

    // ---------- Criteria ----------

    public async Task<List<CriterionResponse>> ListCriteriaAsync(Guid campaignId)
    {
        var campaign = await FindCampaignAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager, StaffRole.Recruiter,
            StaffRole.Interviewer);
        return await CriteriaQuery(campaignId).ToListAsync();
    }

    public async Task<CriterionResponse> CreateCriterionAsync(Guid campaignId, CreateCriterionRequest request)
    {
        var campaign = await FindCampaignAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager, StaffRole.Recruiter);
        EnsureNotCancelled(campaign.Status);
        var (name, description) = ValidateCriterion(request.Name, request.Description, request.MinScore,
            request.MaxScore, request.Order);

        var now = Now();
        var order = request.Order ??
                    (await db.EvaluationCriteria.Where(c => c.CampaignId == campaignId)
                        .MaxAsync(c => (int?)c.Order) ?? 0) + 1;
        var criterion = new EvaluationCriterion
        {
            Id = Guid.CreateVersion7(), CampaignId = campaignId, Name = name, Description = description,
            MinScore = request.MinScore!.Value, MaxScore = request.MaxScore!.Value, Order = order,
            CreatedAt = now, UpdatedAt = now
        };
        db.EvaluationCriteria.Add(criterion);
        await db.SaveChangesAsync();
        return ToResponse(criterion);
    }

    public async Task<CriterionResponse> UpdateCriterionAsync(Guid campaignId, Guid criterionId,
        UpdateCriterionRequest request)
    {
        var campaign = await FindCampaignAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager, StaffRole.Recruiter);
        EnsureNotCancelled(campaign.Status);
        var criterion = await db.EvaluationCriteria
                            .FirstOrDefaultAsync(c => c.Id == criterionId && c.CampaignId == campaignId)
                        ?? throw ApiException.NotFound(CriterionNotFound, "Không tìm thấy tiêu chí.");
        var (name, description) = ValidateCriterion(request.Name, request.Description, request.MinScore,
            request.MaxScore, request.Order);

        var rangeChanged = criterion.MinScore != request.MinScore || criterion.MaxScore != request.MaxScore;
        if (rangeChanged && await db.EvaluationDetails.AnyAsync(d => d.CriterionId == criterionId))
        {
            throw ApiException.Conflict(CriterionInUse,
                "Tiêu chí đã được chấm điểm, không thể đổi thang điểm. Hãy tắt tiêu chí và tạo tiêu chí mới.");
        }

        criterion.Name = name;
        criterion.Description = description;
        criterion.MinScore = request.MinScore!.Value;
        criterion.MaxScore = request.MaxScore!.Value;
        criterion.Order = request.Order ?? criterion.Order;
        criterion.IsActive = request.IsActive ?? criterion.IsActive;
        criterion.UpdatedAt = Now();
        await db.SaveChangesAsync();
        return ToResponse(criterion);
    }

    // ---------- Evaluations ----------

    /// <summary>T17: what the caller may read of this application's evaluations (their own drafts included).</summary>
    public async Task<List<EvaluationResponse>> ListAsync(Guid applicationId)
    {
        var caller = await staffApplications.RequireViewAsync(applicationId);
        var campaignId = await db.Applications.Where(a => a.Id == applicationId).Select(a => a.CampaignId)
            .SingleAsync();
        var readAll = await evaluationAccess.CanReadAllAsync(caller, campaignId);
        if (!readAll && !caller.Roles.Contains(StaffRole.Interviewer))
        {
            throw EvaluationAccess.Forbidden();
        }

        var evaluations = await db.InterviewEvaluations.AsNoTracking()
            .Where(e => e.ApplicationId == applicationId &&
                        (e.InterviewerEmail == caller.Email || (readAll && e.Status == EvaluationStatus.Submitted)))
            .OrderBy(e => e.CreatedAt)
            .Include(e => e.Details).ThenInclude(d => d.Criterion)
            .ToListAsync();
        return evaluations.Select(e => ToResponse(e, caller.Email)).ToList();
    }

    public async Task<EvaluationResponse> CreateAsync(Guid applicationId, SaveEvaluationRequest request)
    {
        var target = await db.Applications.AsNoTracking()
                         .Where(a => a.Id == applicationId)
                         .Select(a => new { a.CampaignId, a.Campaign.ClubId, a.Campaign.Status })
                         .FirstOrDefaultAsync()
                     ?? throw ApiException.NotFound(StaffApplicationService.ApplicationNotFound, "Không tìm thấy hồ sơ.");
        var caller = await access.RequireClubCallerAsync(target.ClubId, StaffRole.Interviewer);
        EnsureNotCancelled(target.Status);
        var slotId = await AssignedSlotAsync(applicationId, caller.Email) ?? throw EvaluationAccess.Forbidden();
        await EnsureInterviewNotPublishedAsync(applicationId);
        var comment = ValidateComment(request.Comment);
        var scores = await ValidateScoresAsync(target.CampaignId, request.Scores);

        var now = Now();
        var evaluation = new InterviewEvaluation
        {
            Id = Guid.CreateVersion7(), ApplicationId = applicationId, SlotId = slotId,
            InterviewerEmail = caller.Email, Comment = comment, CreatedAt = now, UpdatedAt = now,
            Details = scores.Select(s => new EvaluationDetail
            {
                Id = Guid.CreateVersion7(), CriterionId = s.CriterionId, Score = s.Score, Comment = s.Comment
            }).ToList()
        };
        db.InterviewEvaluations.Add(evaluation);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (databaseErrors.IsUniqueViolation(ex,
                                               "UX_InterviewEvaluations_ApplicationInterviewer"))
        {
            var existing = await db.InterviewEvaluations.AsNoTracking()
                .Where(e => e.ApplicationId == applicationId && e.InterviewerEmail == caller.Email)
                .Select(e => e.Id).SingleAsync();
            throw ApiException.Conflict(EvaluationExists, "Bạn đã có phiếu đánh giá cho hồ sơ này.",
                new { evaluationId = existing });
        }

        return await GetAsync(evaluation.Id, caller.Email);
    }

    public async Task<EvaluationResponse> UpdateAsync(Guid evaluationId, SaveEvaluationRequest request)
    {
        var (evaluation, caller) = await LoadOwnAsync(evaluationId);
        var comment = ValidateComment(request.Comment);
        var scores = await ValidateScoresAsync(evaluation.CampaignId, request.Scores);

        await using var transaction = await db.Database.BeginTransactionAsync();
        await LockDraftAsync(evaluationId);
        var details = await db.EvaluationDetails.Where(d => d.EvaluationId == evaluationId).ToListAsync();
        foreach (var score in scores)
        {
            var detail = details.FirstOrDefault(d => d.CriterionId == score.CriterionId);
            if (detail is null)
            {
                db.EvaluationDetails.Add(new EvaluationDetail
                {
                    Id = Guid.CreateVersion7(), EvaluationId = evaluationId, CriterionId = score.CriterionId,
                    Score = score.Score, Comment = score.Comment
                });
            }
            else
            {
                detail.Score = score.Score;
                detail.Comment = score.Comment;
            }
        }

        await db.SaveChangesAsync();
        await db.InterviewEvaluations.Where(e => e.Id == evaluationId)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.Comment, comment).SetProperty(e => e.UpdatedAt, Now()));
        await transaction.CommitAsync();
        return await GetAsync(evaluationId, caller.Email);
    }

    /// <summary>Final: needs a score for every active criterion; afterwards nobody can edit it.</summary>
    public async Task<EvaluationResponse> SubmitAsync(Guid evaluationId)
    {
        var (evaluation, caller) = await LoadOwnAsync(evaluationId);

        await using var transaction = await db.Database.BeginTransactionAsync();
        await LockDraftAsync(evaluationId);
        var missing = await db.EvaluationCriteria
            .Where(c => c.CampaignId == evaluation.CampaignId && c.IsActive &&
                        !db.EvaluationDetails.Any(d => d.EvaluationId == evaluationId && d.CriterionId == c.Id))
            .Select(c => c.Id)
            .ToListAsync();
        var hasCriteria = await db.EvaluationCriteria.AnyAsync(c => c.CampaignId == evaluation.CampaignId && c.IsActive);
        if (missing.Count > 0 || !hasCriteria)
        {
            throw ApiException.Conflict(EvaluationIncomplete,
                hasCriteria ? "Còn tiêu chí chưa chấm điểm." : "Đợt tuyển chưa có tiêu chí đánh giá.",
                new { missingCriterionIds = missing });
        }

        var now = Now();
        await db.InterviewEvaluations.Where(e => e.Id == evaluationId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(e => e.Status, EvaluationStatus.Submitted)
                .SetProperty(e => e.SubmittedAt, now)
                .SetProperty(e => e.UpdatedAt, now));
        await transaction.CommitAsync();
        return await GetAsync(evaluationId, caller.Email);
    }

    // ---------- Recruiter view grants (T17) ----------

    public async Task<List<EvaluationViewerResponse>> ListViewersAsync(Guid campaignId)
    {
        var campaign = await FindCampaignAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        return await ViewerQuery(g => g.CampaignId == campaignId).ToListAsync();
    }

    public async Task<EvaluationViewerResponse> GrantViewerAsync(Guid campaignId, GrantEvaluationViewerRequest request)
    {
        var campaign = await FindCampaignAsync(campaignId);
        var grantedBy = await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        EnsureNotCancelled(campaign.Status);
        var isRecruiter = request.PermissionId is { } permissionId && await db.ClubUserPermissions.AnyAsync(p =>
            p.Id == permissionId && p.ClubId == campaign.ClubId && p.Role == StaffRole.Recruiter &&
            p.Status == PermissionStatus.Active);
        if (!isRecruiter)
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]>
                {
                    ["permissionId"] = ["Phải là quyền RECRUITER đang hoạt động của CLB này."]
                });
        }

        var grant = new EvaluationViewPermission
        {
            Id = Guid.CreateVersion7(), CampaignId = campaignId, PermissionId = request.PermissionId!.Value,
            GrantedBy = grantedBy, GrantedAt = Now()
        };
        db.EvaluationViewPermissions.Add(grant);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (databaseErrors.IsUniqueViolation(ex, "UX_EvaluationViewPermissions_ActiveGrant"))
        {
            throw ApiException.Conflict(ViewerExists, "Người này đã được cấp quyền xem phiếu của đợt tuyển.");
        }

        return await ViewerQuery(g => g.Id == grant.Id).SingleAsync();
    }

    /// <summary>Soft revoke; revoking an already revoked grant is a no-op.</summary>
    public async Task RevokeViewerAsync(Guid campaignId, Guid grantId)
    {
        var campaign = await FindCampaignAsync(campaignId);
        var revokedBy = await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        if (!await db.EvaluationViewPermissions.AnyAsync(g => g.Id == grantId && g.CampaignId == campaignId))
        {
            throw ApiException.NotFound(ViewerNotFound, "Không tìm thấy quyền xem phiếu.");
        }

        var now = Now();
        await db.EvaluationViewPermissions
            .Where(g => g.Id == grantId && g.Status == PermissionStatus.Active)
            .ExecuteUpdateAsync(set => set
                .SetProperty(g => g.Status, PermissionStatus.Revoked)
                .SetProperty(g => g.RevokedBy, revokedBy)
                .SetProperty(g => g.RevokedAt, now));
    }

    // ---------- Helpers ----------

    /// <summary>The slot the application is ACTIVELY booked in, when the email is ACTIVELY assigned to it.</summary>
    private Task<Guid?> AssignedSlotAsync(Guid applicationId, string email) =>
        db.InterviewBookings
            .Where(b => b.ApplicationId == applicationId && b.Status == BookingStatus.Active &&
                        b.Slot.Status == SlotStatus.Active &&
                        db.InterviewAssignments.Any(x =>
                            x.SlotId == b.SlotId && x.InterviewerEmail == email &&
                            x.Status == AssignmentStatus.Active &&
                            x.Permission.Status == PermissionStatus.Active))
            .Select(b => (Guid?)b.SlotId)
            .FirstOrDefaultAsync();

    /// <summary>Author-only, and only while still assigned to the applicant's slot and the round is open.</summary>
    private async Task<(OwnEvaluation Evaluation, ClubCaller Caller)> LoadOwnAsync(Guid evaluationId)
    {
        var evaluation = await db.InterviewEvaluations.AsNoTracking()
                             .Where(e => e.Id == evaluationId)
                             .Select(e => new OwnEvaluation(e.ApplicationId, e.Application.CampaignId,
                                 e.Application.Campaign.ClubId, e.Application.Campaign.Status, e.InterviewerEmail))
                             .FirstOrDefaultAsync()
                         ?? throw ApiException.NotFound(EvaluationNotFound, "Không tìm thấy phiếu đánh giá.");
        var caller = await access.RequireClubCallerAsync(evaluation.ClubId, StaffRole.ClubManager,
            StaffRole.Recruiter, StaffRole.Interviewer);
        if (evaluation.InterviewerEmail != caller.Email ||
            await AssignedSlotAsync(evaluation.ApplicationId, caller.Email) is null)
        {
            throw EvaluationAccess.Forbidden();
        }

        EnsureNotCancelled(evaluation.CampaignStatus);
        await EnsureInterviewNotPublishedAsync(evaluation.ApplicationId);
        return (evaluation, caller);
    }

    /// <summary>Row lock so an edit and a submit of the same evaluation cannot interleave.</summary>
    private async Task LockDraftAsync(Guid evaluationId)
    {
        var status = await db.Database.SqlQuery<string>($"""
            SELECT "Status" AS "Value" FROM "InterviewEvaluations" WHERE "Id" = {evaluationId} FOR UPDATE
            """).SingleAsync();
        if (status != "DRAFT")
        {
            throw ApiException.Conflict(EvaluationSubmitted, "Phiếu đã gửi, không thể sửa.");
        }
    }

    private async Task EnsureInterviewNotPublishedAsync(Guid applicationId)
    {
        if (await db.RoundResults.AnyAsync(r =>
                r.ApplicationId == applicationId && r.RoundType == RoundType.Interview && r.IsPublished))
        {
            throw ApiException.Conflict(InterviewPublished, "Kết quả phỏng vấn đã công bố, không thể sửa phiếu.");
        }
    }

    private async Task<List<ValidScore>> ValidateScoresAsync(Guid campaignId, List<EvaluationScoreRequest>? scores)
    {
        scores ??= [];
        var criteria = await db.EvaluationCriteria.AsNoTracking()
            .Where(c => c.CampaignId == campaignId && c.IsActive)
            .ToDictionaryAsync(c => c.Id);
        var errors = new Dictionary<string, string[]>();
        var valid = new List<ValidScore>();
        var seen = new HashSet<Guid>();
        for (var i = 0; i < scores.Count; i++)
        {
            var score = scores[i];
            if (score.CriterionId is not { } criterionId || !criteria.TryGetValue(criterionId, out var criterion))
            {
                errors[$"scores[{i}].criterionId"] = ["Tiêu chí không tồn tại hoặc đã tắt."];
                continue;
            }

            if (!seen.Add(criterionId))
            {
                errors[$"scores[{i}].criterionId"] = ["Mỗi tiêu chí chỉ chấm một lần."];
                continue;
            }

            if (score.Score is not { } value || value < criterion.MinScore || value > criterion.MaxScore)
            {
                errors[$"scores[{i}].score"] = [$"Điểm phải từ {criterion.MinScore} đến {criterion.MaxScore}."];
                continue;
            }

            var comment = string.IsNullOrWhiteSpace(score.Comment) ? null : score.Comment.Trim();
            if (comment is { Length: > MaxScoreCommentLength })
            {
                errors[$"scores[{i}].comment"] = [$"Nhận xét tối đa {MaxScoreCommentLength} ký tự."];
                continue;
            }

            valid.Add(new ValidScore(criterionId, value, comment));
        }

        return errors.Count > 0
            ? throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors)
            : valid;
    }

    private static string? ValidateComment(string? comment)
    {
        var trimmed = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        return trimmed is { Length: > MaxCommentLength }
            ? throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]> { ["comment"] = [$"Nhận xét tối đa {MaxCommentLength} ký tự."] })
            : trimmed;
    }

    private static (string Name, string? Description) ValidateCriterion(string? name, string? description,
        int? minScore, int? maxScore, int? order)
    {
        var errors = new Dictionary<string, string[]>();
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is 0 or > 200)
        {
            errors["name"] = ["Bắt buộc, tối đa 200 ký tự."];
        }

        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (trimmedDescription is { Length: > 1000 })
        {
            errors["description"] = ["Tối đa 1000 ký tự."];
        }

        if (minScore is not { } min || maxScore is not { } max || min < 0 || max > 100 || min >= max)
        {
            errors["maxScore"] = ["Thang điểm phải thỏa 0 ≤ minScore < maxScore ≤ 100."];
        }

        if (order is < 0)
        {
            errors["order"] = ["Thứ tự không được âm."];
        }

        return errors.Count > 0
            ? throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors)
            : (trimmedName, trimmedDescription);
    }

    private async Task<EvaluationResponse> GetAsync(Guid evaluationId, string callerEmail)
    {
        var evaluation = await db.InterviewEvaluations.AsNoTracking()
            .Include(e => e.Details).ThenInclude(d => d.Criterion)
            .SingleAsync(e => e.Id == evaluationId);
        return ToResponse(evaluation, callerEmail);
    }

    private async Task<CampaignInfo> FindCampaignAsync(Guid campaignId) =>
        await db.RecruitmentCampaigns.AsNoTracking()
            .Where(c => c.Id == campaignId)
            .Select(c => new CampaignInfo(c.ClubId, c.Status))
            .FirstOrDefaultAsync()
        ?? throw ApiException.NotFound(ApplicationService.CampaignNotFound, "Không tìm thấy đợt tuyển.");

    private static void EnsureNotCancelled(CampaignStatus status)
    {
        if (status == CampaignStatus.Cancelled)
        {
            throw ApiException.Conflict(InterviewSlotService.CampaignCancelled, "Đợt tuyển đã bị hủy.");
        }
    }

    internal IQueryable<CriterionResponse> CriteriaQuery(Guid campaignId) =>
        db.EvaluationCriteria.AsNoTracking()
            .Where(c => c.CampaignId == campaignId)
            .OrderBy(c => c.Order).ThenBy(c => c.CreatedAt)
            .Select(c => new CriterionResponse(c.Id, c.CampaignId, c.Name, c.Description, c.MinScore, c.MaxScore,
                c.Order, c.IsActive));

    private IQueryable<EvaluationViewerResponse> ViewerQuery(
        System.Linq.Expressions.Expression<Func<EvaluationViewPermission, bool>> filter) =>
        db.EvaluationViewPermissions.AsNoTracking()
            .Where(filter)
            .OrderBy(g => g.GrantedAt)
            .Select(g => new EvaluationViewerResponse(g.Id, g.CampaignId, g.PermissionId, g.Permission.Email,
                g.Status, g.GrantedBy, g.GrantedAt, g.RevokedBy, g.RevokedAt));

    private static CriterionResponse ToResponse(EvaluationCriterion c) =>
        new(c.Id, c.CampaignId, c.Name, c.Description, c.MinScore, c.MaxScore, c.Order, c.IsActive);

    private static EvaluationResponse ToResponse(InterviewEvaluation e, string callerEmail) =>
        new(e.Id, e.ApplicationId, e.SlotId, e.InterviewerEmail, e.Status, e.Comment, e.CreatedAt, e.UpdatedAt,
            e.SubmittedAt, e.InterviewerEmail == callerEmail,
            e.Details.OrderBy(d => d.Criterion.Order).ThenBy(d => d.Criterion.CreatedAt)
                .Select(d => new EvaluationScoreResponse(d.CriterionId, d.Criterion.Name, d.Score, d.Comment))
                .ToList());

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private sealed record CampaignInfo(Guid ClubId, CampaignStatus Status);

    private sealed record OwnEvaluation(Guid ApplicationId, Guid CampaignId, Guid ClubId, CampaignStatus CampaignStatus,
        string InterviewerEmail);

    private sealed record ValidScore(Guid CriterionId, int Score, string? Comment);
}
