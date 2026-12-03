using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.DTOs.Stats;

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
