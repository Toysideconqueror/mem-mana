using System.Globalization;
using ClubPass.Api.Common;
using ClubPass.Api.Features.Applications;
using ClubPass.Api.Features.Bookings;
using ClubPass.Api.Features.Campaigns;
using ClubPass.Api.Features.Screening;
using ClubPass.Api.Features.StaffPermissions;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClubPass.Api.Features.Stats;

/// <summary>
/// T21: the whole funnel of one campaign, computed live from the business tables (no snapshot table). Counts use
/// the recorded decisions (published or not), so staff can follow the round while it is being scored.
/// </summary>
public sealed class CampaignStatsService(AppDbContext db, ClubAccessService access)
{
    public const string NoData = "Chưa có dữ liệu";

    public const string AttendanceNote =
        "Chưa triển khai điểm danh nên không có chỉ số tham gia/vắng mặt phỏng vấn.";

    public async Task<CampaignStatsResponse> GetAsync(Guid campaignId)
    {
        var clubId = await db.RecruitmentCampaigns.AsNoTracking()
                         .Where(c => c.Id == campaignId)
                         .Select(c => (Guid?)c.ClubId)
                         .FirstOrDefaultAsync()
                     ?? throw ApiException.NotFound(ApplicationService.CampaignNotFound, "Không tìm thấy đợt tuyển.");
        await access.RequireClubRoleAsync(clubId, StaffRole.ClubManager, StaffRole.Recruiter);

        var rows = await db.Applications.AsNoTracking()
            .Where(a => a.CampaignId == campaignId)
            .Select(a => new
            {
                Screening = db.RoundResults
                    .Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Screening)
                    .Select(r => (RoundDecision?)r.Decision).FirstOrDefault(),
                Invited = db.InterviewInvitations.Any(i =>
                    i.ApplicationId == a.Id && i.Status == InvitationStatus.Active),
                Booked = db.InterviewBookings.Any(b => b.ApplicationId == a.Id && b.Status == BookingStatus.Active),
                Interview = db.RoundResults
                    .Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Interview)
                    .Select(r => (RoundDecision?)r.Decision).FirstOrDefault()
            })
            .ToListAsync();

        var total = rows.Count;
        var screeningPass = rows.Count(r => r.Screening == RoundDecision.Pass);
        var screeningFail = rows.Count(r => r.Screening == RoundDecision.Fail);
        var invited = rows.Count(r => r.Invited);
        var booked = rows.Count(r => r.Invited && r.Booked);
        var interviewPass = rows.Count(r => r.Invited && r.Interview == RoundDecision.Pass);
        var interviewFail = rows.Count(r => r.Invited && r.Interview == RoundDecision.Fail);

        return new CampaignStatsResponse(
            total, screeningPass, screeningFail, total - screeningPass - screeningFail,
            invited, booked, interviewPass, interviewFail, invited - interviewPass - interviewFail,
            [
                Rate("screeningPassRate", "Tỷ lệ qua vòng hồ sơ", screeningPass, total),
                Rate("bookingRate", "Tỷ lệ đã đặt lịch / được mời", booked, invited),
                Rate("interviewPassRate", "Tỷ lệ qua phỏng vấn / được mời", interviewPass, invited),
                Rate("acceptanceRate", "Tỷ lệ trúng tuyển / tổng hồ sơ", interviewPass, total)
            ],
            AttendanceNote);
    }

    private static StatRateResponse Rate(string key, string label, int numerator, int denominator)
    {
        if (denominator == 0)
        {
            return new StatRateResponse(key, label, numerator, denominator, null, NoData);
        }

        var percent = Math.Round(100.0 * numerator / denominator, 1);
        return new StatRateResponse(key, label, numerator, denominator, percent,
            $"{percent.ToString("0.#", CultureInfo.InvariantCulture)}% ({numerator}/{denominator})");
    }
}

/// <summary>GET /api/campaigns/{id}/stats.</summary>
public sealed record CampaignStatsResponse(
    int TotalApplications,
    int ScreeningPass,
    int ScreeningFail,
    int ScreeningUndecided,
    int Invited,
    int Booked,
    int InterviewPass,
    int InterviewFail,
    int InterviewUndecided,
    List<StatRateResponse> Rates,
    string Note);

/// <summary>A rate with its numerator and denominator; Percent is null and Display "Chưa có dữ liệu" when 0/0.</summary>
public sealed record StatRateResponse(
    string Key,
    string Label,
    int Numerator,
    int Denominator,
    double? Percent,
    string Display);

[ApiController]
[Authorize]
public sealed class CampaignStatsController(CampaignStatsService stats) : ControllerBase
{
    [HttpGet("api/campaigns/{campaignId:guid}/stats")]
    public Task<CampaignStatsResponse> Get(Guid campaignId) => stats.GetAsync(campaignId);
}
