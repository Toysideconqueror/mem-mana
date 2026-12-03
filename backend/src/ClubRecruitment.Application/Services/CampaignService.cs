using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T6: CLUB_MANAGER (or SYSTEM_ADMIN) creates campaigns as DRAFT (with the SCREENING and INTERVIEW rounds), edits
/// them and moves them DRAFT → PUBLISHED → CLOSED, or to CANCELLED from any state; RECRUITER can read them.
/// T7: anonymous read of PUBLISHED/CLOSED campaigns of active clubs. State changes are conditional updates, so two
/// parallel calls never both win.
/// </summary>
public sealed class CampaignService(IAppDbContext db, ClubAccessService access, TimeProvider timeProvider)
{
    public const string ClubInactive = "CLUB_INACTIVE";
    public const string InvalidTransition = "CAMPAIGN_INVALID_TRANSITION";
    public const string ScheduleLocked = "CAMPAIGN_SCHEDULE_LOCKED";
    public const string Ended = "CAMPAIGN_ENDED";
    private const int MaxTitle = 200;
    private const int MaxDescription = 4000;

    public async Task<List<CampaignResponse>> ListAsync(Guid clubId, CampaignStatus? status)
    {
        await access.RequireClubRoleAsync(clubId, StaffRole.ClubManager, StaffRole.Recruiter);
        await FindClubAsync(clubId);

        var query = db.RecruitmentCampaigns.AsNoTracking().Where(c => c.ClubId == clubId);
        if (status is not null)
        {
            query = query.Where(c => c.Status == status);
        }

        var now = Now();
        return await ProjectStaff(query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id), now)
            .ToListAsync();
    }

    public async Task<CampaignResponse> CreateAsync(Guid clubId, CampaignRequest request)
    {
        var isActive = await FindClubAsync(clubId);
        var createdBy = await access.RequireClubRoleAsync(clubId, StaffRole.ClubManager);
        if (!isActive)
        {
            throw ApiException.Conflict(ClubInactive, "Câu lạc bộ đã ngừng hoạt động.");
        }

        var now = Now();
        var valid = Validate(request, now);
        var campaign = new RecruitmentCampaign
        {
            Id = Guid.CreateVersion7(),
            ClubId = clubId,
            Title = valid.Title,
            Description = valid.Description,
            Status = CampaignStatus.Draft,
            OpenAt = valid.OpenAt,
            CloseAt = valid.CloseAt,
            CreatedBy = createdBy,
            CreatedAt = now,
            UpdatedAt = now,
            Rounds =
            [
                new CampaignRound
                {
                    Id = Guid.CreateVersion7(), RoundType = RoundType.Screening, Order = 1, Name = "Vòng 1: Xét hồ sơ"
                },
                new CampaignRound
                {
                    Id = Guid.CreateVersion7(), RoundType = RoundType.Interview, Order = 2, Name = "Vòng 2: Phỏng vấn"
                }
            ]
        };
        db.RecruitmentCampaigns.Add(campaign);
        await db.SaveChangesAsync();
        return await GetResponseAsync(campaign.Id);
    }

    public async Task<CampaignResponse> GetAsync(Guid campaignId)
    {
        var campaign = await FindAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager, StaffRole.Recruiter);
        return await GetResponseAsync(campaignId);
    }

    /// <summary>DRAFT: everything. PUBLISHED/CLOSED: title and description only. CANCELLED: nothing.</summary>
    public async Task<CampaignResponse> UpdateAsync(Guid campaignId, CampaignRequest request)
    {
        var campaign = await FindAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        if (campaign.Status == CampaignStatus.Cancelled)
        {
            throw ApiException.Conflict(InterviewSlotService.CampaignCancelled, "Đợt tuyển đã bị hủy, không thể sửa.");
        }

        var now = Now();
        int updated;
        if (campaign.Status == CampaignStatus.Draft)
        {
            var valid = Validate(request, now);
            updated = await db.RecruitmentCampaigns
                .Where(c => c.Id == campaignId && c.Status == CampaignStatus.Draft)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(c => c.Title, valid.Title)
                    .SetProperty(c => c.Description, valid.Description)
                    .SetProperty(c => c.OpenAt, valid.OpenAt)
                    .SetProperty(c => c.CloseAt, valid.CloseAt)
                    .SetProperty(c => c.UpdatedAt, now));
        }
        else
        {
            // PUBLISHED/CLOSED: the schedule is locked. openAt/closeAt may be omitted, or sent back unchanged (the
            // frontend round-trips them with millisecond precision, the database keeps microseconds), and a past
            // closeAt is fine here: only title and description change.
            var valid = ValidateText(request);
            if (ChangesSchedule(request.OpenAt, campaign.OpenAt) || ChangesSchedule(request.CloseAt, campaign.CloseAt))
            {
                throw ApiException.Conflict(ScheduleLocked,
                    "Đợt tuyển đã công khai: chỉ được sửa tên và mô tả, không đổi thời gian nhận hồ sơ.");
            }

            updated = await db.RecruitmentCampaigns
                .Where(c => c.Id == campaignId && c.Status == campaign.Status)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(c => c.Title, valid.Title)
                    .SetProperty(c => c.Description, valid.Description)
                    .SetProperty(c => c.UpdatedAt, now));
        }

        if (updated == 0)
        {
            throw ApiException.Conflict(InvalidTransition, "Trạng thái đợt tuyển vừa thay đổi, vui lòng tải lại.");
        }

        return await GetResponseAsync(campaignId);
    }

    public async Task<CampaignResponse> PublishAsync(Guid campaignId)
    {
        var campaign = await FindAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        var now = Now();
        if (campaign.Status == CampaignStatus.Draft && campaign.CloseAt <= now)
        {
            throw ApiException.Conflict(Ended, "Đã quá thời gian đóng nhận hồ sơ, hãy sửa lịch trước khi công khai.");
        }

        await TransitionAsync(campaignId, CampaignStatus.Draft, CampaignStatus.Published, now);
        return await GetResponseAsync(campaignId);
    }

    public async Task<CampaignResponse> CloseAsync(Guid campaignId)
    {
        var campaign = await FindAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        await TransitionAsync(campaignId, CampaignStatus.Published, CampaignStatus.Closed, Now());
        return await GetResponseAsync(campaignId);
    }

    /// <summary>From any state; already cancelled is a success.</summary>
    public async Task CancelAsync(Guid campaignId)
    {
        var campaign = await FindAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        var now = Now();
        await db.RecruitmentCampaigns
            .Where(c => c.Id == campaignId && c.Status != CampaignStatus.Cancelled)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(c => c.Status, CampaignStatus.Cancelled)
                .SetProperty(c => c.UpdatedAt, now));
    }

    public async Task<List<PublicCampaignResponse>> ListPublicAsync(Guid? clubId)
    {
        var query = PublicQuery();
        if (clubId is not null)
        {
            query = query.Where(c => c.ClubId == clubId);
        }

        return await ProjectPublic(query.OrderByDescending(c => c.OpenAt).ThenBy(c => c.Id), Now()).ToListAsync();
    }

    public async Task<PublicCampaignResponse> GetPublicAsync(Guid campaignId) =>
        await ProjectPublic(PublicQuery().Where(c => c.Id == campaignId), Now()).FirstOrDefaultAsync()
        ?? throw ApiException.NotFound(ApplicationService.CampaignNotFound, "Không tìm thấy đợt tuyển.");

    private async Task TransitionAsync(Guid campaignId, CampaignStatus from, CampaignStatus to, DateTime now)
    {
        // Conditional on the expected state: of two parallel calls only one moves it.
        var updated = await db.RecruitmentCampaigns
            .Where(c => c.Id == campaignId && c.Status == from)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(c => c.Status, to)
                .SetProperty(c => c.UpdatedAt, now));
        if (updated == 0)
        {
            throw ApiException.Conflict(InvalidTransition,
                $"Chỉ chuyển được đợt tuyển từ {from.ToString().ToUpperInvariant()} sang {to.ToString().ToUpperInvariant()}.");
        }
    }

    private IQueryable<RecruitmentCampaign> PublicQuery() =>
        db.RecruitmentCampaigns.AsNoTracking().Where(c =>
            (c.Status == CampaignStatus.Published || c.Status == CampaignStatus.Closed) && c.Club.IsActive);

    private IQueryable<CampaignResponse> ProjectStaff(IQueryable<RecruitmentCampaign> query, DateTime now) =>
        query.Select(c => new CampaignResponse(
            c.Id, c.ClubId, c.Club.Name, c.Title, c.Description, c.Status, c.OpenAt, c.CloseAt,
            c.Status == CampaignStatus.Published && c.OpenAt <= now && now < c.CloseAt,
            c.Rounds.OrderBy(r => r.Order).Select(r => new CampaignRoundResponse(r.RoundType, r.Order, r.Name)).ToList(),
            db.Applications.Count(a => a.CampaignId == c.Id),
            c.CreatedBy, c.CreatedAt, c.UpdatedAt));

    private static IQueryable<PublicCampaignResponse> ProjectPublic(IQueryable<RecruitmentCampaign> query,
        DateTime now) =>
        query.Select(c => new PublicCampaignResponse(
            c.Id, c.ClubId, c.Club.Name, c.Club.Slug, c.Title, c.Description, c.Status, c.OpenAt, c.CloseAt,
            c.Status == CampaignStatus.Published && c.OpenAt <= now && now < c.CloseAt,
            c.Rounds.OrderBy(r => r.Order).Select(r => new CampaignRoundResponse(r.RoundType, r.Order, r.Name))
                .ToList()));

    private async Task<CampaignResponse> GetResponseAsync(Guid campaignId) =>
        await ProjectStaff(db.RecruitmentCampaigns.AsNoTracking().Where(c => c.Id == campaignId), Now())
            .SingleAsync();

    private async Task<bool> FindClubAsync(Guid clubId)
    {
        var club = await db.Clubs.AsNoTracking()
            .Where(c => c.Id == clubId)
            .Select(c => new { c.IsActive })
            .FirstOrDefaultAsync();
        return club?.IsActive ?? throw ApiException.NotFound(ClubService.ClubNotFound, "Không tìm thấy câu lạc bộ.");
    }

    private async Task<CampaignTarget> FindAsync(Guid campaignId) =>
        await db.RecruitmentCampaigns.AsNoTracking()
            .Where(c => c.Id == campaignId)
            .Select(c => new CampaignTarget(c.ClubId, c.Status, c.OpenAt, c.CloseAt))
            .FirstOrDefaultAsync()
        ?? throw ApiException.NotFound(ApplicationService.CampaignNotFound, "Không tìm thấy đợt tuyển.");

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private static bool ChangesSchedule(DateTime? sent, DateTime stored) =>
        sent is { } value && Math.Abs((Utc(value) - stored).TotalMilliseconds) >= 1;

    private static ValidText ValidateText(CampaignRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var (title, description) = CheckText(request, errors);
        if (errors.Count > 0)
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors);
        }

        return new ValidText(title, description);
    }

    private static (string Title, string? Description) CheckText(CampaignRequest request,
        Dictionary<string, string[]> errors)
    {
        var title = request.Title?.Trim() ?? "";
        if (title.Length == 0 || title.Length > MaxTitle)
        {
            errors["title"] = [$"Tên đợt tuyển bắt buộc, tối đa {MaxTitle} ký tự."];
        }

        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (description?.Length > MaxDescription)
        {
            errors["description"] = [$"Mô tả tối đa {MaxDescription} ký tự."];
        }

        return (title, description);
    }

    private static ValidCampaign Validate(CampaignRequest request, DateTime now)
    {
        var errors = new Dictionary<string, string[]>();
        var (title, description) = CheckText(request, errors);

        DateTime? openAt = request.OpenAt is { } o ? Utc(o) : null;
        DateTime? closeAt = request.CloseAt is { } c ? Utc(c) : null;
        if (openAt is null)
        {
            errors["openAt"] = ["Bắt buộc nhập thời gian mở nhận hồ sơ."];
        }

        if (closeAt is null)
        {
            errors["closeAt"] = ["Bắt buộc nhập thời gian đóng nhận hồ sơ."];
        }
        else if (openAt is not null && openAt >= closeAt)
        {
            errors["closeAt"] = ["Thời gian đóng phải sau thời gian mở."];
        }
        else if (closeAt <= now)
        {
            errors["closeAt"] = ["Thời gian đóng phải ở tương lai."];
        }

        if (errors.Count > 0)
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors);
        }

        return new ValidCampaign(title, description, openAt!.Value, closeAt!.Value);
    }

    private static DateTime Utc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value
    };

    private sealed record CampaignTarget(Guid ClubId, CampaignStatus Status, DateTime OpenAt, DateTime CloseAt);

    private sealed record ValidText(string Title, string? Description);

    private sealed record ValidCampaign(string Title, string? Description, DateTime OpenAt, DateTime CloseAt);
}
