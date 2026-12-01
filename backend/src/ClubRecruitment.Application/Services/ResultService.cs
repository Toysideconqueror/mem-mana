using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Results;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class ResultService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext,
    IApplicantEmailService? emailService = null) : IResultService
{
    public async Task<IReadOnlyList<Round2CandidateAggregationResponse>> GetRound2AggregationAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var interviewRound = await dbContext.CampaignRounds
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.CampaignId == campaignId && r.RoundType == CampaignRoundType.INTERVIEW,
                cancellationToken)
            ?? throw new NotFoundException("Interview round not found.", "ROUND_NOT_FOUND");

        var applications = await dbContext.Applications
            .AsNoTracking()
            .Where(a => a.CampaignId == campaignId)
            .OrderBy(a => a.StudentCode)
            .ToListAsync(cancellationToken);

        var submittedEvaluations = await dbContext.InterviewEvaluations
            .AsNoTracking()
            .Where(e => e.Status == EvaluationStatus.SUBMITTED
                && e.Application != null
                && e.Application.CampaignId == campaignId)
            .ToListAsync(cancellationToken);

        var permittedEvaluations = await EvaluationVisibilityFilter.FilterPermittedEvaluationsAsync(
            dbContext,
            actor,
            campaign.ClubId,
            campaignId,
            submittedEvaluations,
            cancellationToken);

        var evalByApp = permittedEvaluations
            .GroupBy(e => e.ApplicationId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var round2Results = await dbContext.RoundResults
            .AsNoTracking()
            .Where(rr => rr.CampaignRoundId == interviewRound.Id)
            .ToDictionaryAsync(rr => rr.ApplicationId, cancellationToken);

        return applications.Select(app =>
        {
            var evals = evalByApp.GetValueOrDefault(app.Id);
            var count = evals?.Count ?? 0;
            decimal? avg = count > 0
                ? Math.Round(evals!.Average(e => e.TotalWeightedScore), 2, MidpointRounding.AwayFromZero)
                : null;
            var rr = round2Results.GetValueOrDefault(app.Id);

            return new Round2CandidateAggregationResponse(
                app.Id,
                app.FullName,
                app.StudentCode,
                count,
                avg,
                rr?.Id,
                rr?.Decision,
                rr?.IsPublished ?? false);
        }).ToList();
    }

    public async Task<RoundResultDetailResponse> RecordRound2DecisionAsync(
        Guid applicationId,
        RecordRound2DecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Decision))
        {
            throw new BadRequestException("Invalid Round 2 decision.", "INVALID_DECISION");
        }

        var application = await dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Campaign)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application not found.", "APPLICATION_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            application.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var interviewRound = await dbContext.CampaignRounds
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.CampaignId == application.CampaignId && r.RoundType == CampaignRoundType.INTERVIEW,
                cancellationToken)
            ?? throw new NotFoundException("Interview round not found.", "ROUND_NOT_FOUND");

        var existing = await dbContext.RoundResults
            .FirstOrDefaultAsync(
                rr => rr.ApplicationId == applicationId && rr.CampaignRoundId == interviewRound.Id,
                cancellationToken);

        if (existing is { IsPublished: true })
        {
            throw new ConflictException(
                "Published Round 2 result requires the explicit override endpoint with a mandatory reason.",
                "RESULT_ALREADY_PUBLISHED");
        }

        var utcNow = DateTime.UtcNow;
        if (existing is null)
        {
            existing = new RoundResult
            {
                Id = Guid.NewGuid(),
                ApplicationId = applicationId,
                CampaignRoundId = interviewRound.Id,
                Decision = request.Decision,
                InternalNote = request.InternalNote?.Trim(),
                DecidedByUserId = actor.Id,
                DecidedAtUtc = utcNow,
                IsPublished = false
            };
            dbContext.RoundResults.Add(existing);
        }
        else
        {
            existing.Decision = request.Decision;
            existing.InternalNote = request.InternalNote?.Trim();
            existing.DecidedByUserId = actor.Id;
            existing.DecidedAtUtc = utcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new RoundResultDetailResponse(
            existing.Id,
            application.Id,
            application.FullName,
            application.StudentCode,
            interviewRound.Id,
            CampaignRoundType.INTERVIEW,
            existing.Decision,
            existing.InternalNote,
            existing.IsPublished,
            existing.DecidedAtUtc,
            existing.PublishedAtUtc,
            existing.EmailNotificationError);
    }

    public async Task<PublishRound2SummaryResponse> PublishRound2ResultsAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .Include(c => c.Club)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var interviewRound = await dbContext.CampaignRounds
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.CampaignId == campaignId && r.RoundType == CampaignRoundType.INTERVIEW,
                cancellationToken)
            ?? throw new NotFoundException("Interview round not found.", "ROUND_NOT_FOUND");

        var toPublish = await dbContext.RoundResults
            .Include(rr => rr.Application)
            .Where(rr => rr.CampaignRoundId == interviewRound.Id
                && !rr.IsPublished
                && (rr.Decision == RoundDecision.PASS || rr.Decision == RoundDecision.FAIL)
                && rr.Application != null)
            .ToListAsync(cancellationToken);

        var utcNow = DateTime.UtcNow;
        foreach (var rr in toPublish)
        {
            rr.IsPublished = true;
            rr.PublishedByUserId = actor.Id;
            rr.PublishedAtUtc = utcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var emailSucceeded = 0;
        var emailFailed = 0;
        var clubName = campaign.Club?.Name ?? string.Empty;

        foreach (var rr in toPublish)
        {
            var app = rr.Application!;
            EmailSendOutcome outcome;

            if (emailService is null)
            {
                outcome = new EmailSendOutcome(false, "Email service is not configured.");
            }
            else
            {
                try
                {
                    outcome = await emailService.SendFinalResultAsync(
                        campaign.ClubId,
                        app.Id,
                        app.Email,
                        app.FullName,
                        clubName,
                        campaign.Title,
                        rr.Decision == RoundDecision.PASS,
                        deduplicationKey: $"round2-publish:{rr.Id}",
                        cancellationToken);
                }
                catch (Exception ex)
                {
                    outcome = new EmailSendOutcome(false, ex.Message);
                }
            }

            if (outcome.Succeeded)
            {
                emailSucceeded++;
                rr.EmailNotificationError = null;
            }
            else
            {
                emailFailed++;
                rr.EmailNotificationError = outcome.ErrorMessage;
            }
        }

        if (toPublish.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new PublishRound2SummaryResponse(
            campaignId,
            toPublish.Count,
            toPublish.Count(x => x.Decision == RoundDecision.PASS),
            toPublish.Count(x => x.Decision == RoundDecision.FAIL),
            emailSucceeded,
            emailFailed);
    }

    public async Task<RoundResultDetailResponse> OverridePublishedResultAsync(
        Guid roundResultId,
        OverridePublishedResultRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.NewDecision is not (RoundDecision.PASS or RoundDecision.FAIL))
        {
            throw new BadRequestException("Override decision must be PASS or FAIL.", "INVALID_DECISION");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new BadRequestException("A clear reason is required when overriding a published result.", "OVERRIDE_REASON_REQUIRED");
        }

        var roundResult = await dbContext.RoundResults
            .Include(rr => rr.Application)
                .ThenInclude(a => a!.Campaign)
                    .ThenInclude(c => c!.Club)
            .Include(rr => rr.CampaignRound)
            .FirstOrDefaultAsync(rr => rr.Id == roundResultId, cancellationToken)
            ?? throw new NotFoundException("Round result not found.", "RESULT_NOT_FOUND");

        if (!roundResult.IsPublished)
        {
            throw new BadRequestException("Result is not yet published; update it normally instead.", "RESULT_NOT_PUBLISHED");
        }

        // Only CLUB_MANAGER (or SYSTEM_ADMIN) may override an already-published result!
        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            roundResult.Application!.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER],
            cancellationToken);

        var previousDecision = roundResult.Decision;
        if (previousDecision == request.NewDecision)
        {
            throw new BadRequestException("New decision is identical to the current published decision.", "SAME_DECISION");
        }

        var utcNow = DateTime.UtcNow;
        var history = new RoundResultHistory
        {
            Id = Guid.NewGuid(),
            RoundResultId = roundResult.Id,
            PreviousDecision = previousDecision,
            NewDecision = request.NewDecision,
            Reason = request.Reason.Trim(),
            ChangedByUserId = actor.Id,
            ChangedAtUtc = utcNow
        };

        roundResult.Decision = request.NewDecision;
        roundResult.DecidedByUserId = actor.Id;
        roundResult.DecidedAtUtc = utcNow;
        roundResult.PublishedByUserId = actor.Id;
        roundResult.PublishedAtUtc = utcNow;

        dbContext.RoundResultHistories.Add(history);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (emailService is not null && roundResult.CampaignRound?.RoundType == CampaignRoundType.INTERVIEW)
        {
            try
            {
                var outcome = await emailService.SendFinalResultAsync(
                    roundResult.Application.Campaign.ClubId,
                    roundResult.ApplicationId,
                    roundResult.Application.Email,
                    roundResult.Application.FullName,
                    roundResult.Application.Campaign.Club?.Name ?? string.Empty,
                    roundResult.Application.Campaign.Title,
                    request.NewDecision == RoundDecision.PASS,
                    deduplicationKey: $"round2-override:{history.Id}",
                    cancellationToken);

                roundResult.EmailNotificationError = outcome.Succeeded ? null : outcome.ErrorMessage;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                roundResult.EmailNotificationError = ex.Message;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        return new RoundResultDetailResponse(
            roundResult.Id,
            roundResult.ApplicationId,
            roundResult.Application.FullName,
            roundResult.Application.StudentCode,
            roundResult.CampaignRoundId,
            roundResult.CampaignRound!.RoundType,
            roundResult.Decision,
            roundResult.InternalNote,
            roundResult.IsPublished,
            roundResult.DecidedAtUtc,
            roundResult.PublishedAtUtc,
            roundResult.EmailNotificationError);
    }

    public async Task<IReadOnlyList<RoundResultHistoryResponse>> GetRoundResultHistoryAsync(
        Guid roundResultId,
        CancellationToken cancellationToken = default)
    {
        var roundResult = await dbContext.RoundResults
            .AsNoTracking()
            .Include(rr => rr.Application)
                .ThenInclude(a => a!.Campaign)
            .FirstOrDefaultAsync(rr => rr.Id == roundResultId, cancellationToken)
            ?? throw new NotFoundException("Round result not found.", "RESULT_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            roundResult.Application!.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        return await dbContext.RoundResultHistories
            .AsNoTracking()
            .Where(h => h.RoundResultId == roundResultId)
            .OrderByDescending(h => h.ChangedAtUtc)
            .Select(h => new RoundResultHistoryResponse(
                h.Id,
                h.RoundResultId,
                h.PreviousDecision,
                h.NewDecision,
                h.Reason,
                h.ChangedByUserId,
                h.ChangedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<CampaignStatisticsResponse> GetCampaignStatisticsAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .Include(c => c.Club)
            .Include(c => c.Rounds)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var totalApplications = await dbContext.Applications
            .AsNoTracking()
            .CountAsync(a => a.CampaignId == campaignId, cancellationToken);

        var r1RoundId = campaign.Rounds.FirstOrDefault(r => r.RoundType == CampaignRoundType.SCREENING)?.Id;
        var r2RoundId = campaign.Rounds.FirstOrDefault(r => r.RoundType == CampaignRoundType.INTERVIEW)?.Id;

        var r1Pass = 0;
        var r1Fail = 0;
        if (r1RoundId.HasValue)
        {
            var r1Groups = await dbContext.RoundResults
                .AsNoTracking()
                .Where(rr => rr.CampaignRoundId == r1RoundId.Value)
                .GroupBy(rr => rr.Decision)
                .Select(g => new { Decision = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            r1Pass = r1Groups.FirstOrDefault(x => x.Decision == RoundDecision.PASS)?.Count ?? 0;
            r1Fail = r1Groups.FirstOrDefault(x => x.Decision == RoundDecision.FAIL)?.Count ?? 0;
        }
        var r1Pending = Math.Max(0, totalApplications - r1Pass - r1Fail);

        var invitedCount = await dbContext.InterviewInvitations
            .AsNoTracking()
            .CountAsync(i => i.CampaignId == campaignId && i.Status == InvitationStatus.ACTIVE, cancellationToken);

        var bookingGroups = await dbContext.InterviewBookings
            .AsNoTracking()
            .Where(b => b.Status == BookingStatus.ACTIVE && b.Slot != null && b.Slot.CampaignId == campaignId)
            .GroupBy(b => b.AttendanceStatus)
            .Select(g => new { Attendance = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var attendedCount = bookingGroups.FirstOrDefault(x => x.Attendance == AttendanceStatus.ATTENDED)?.Count ?? 0;
        var absentCount = bookingGroups.FirstOrDefault(x => x.Attendance == AttendanceStatus.ABSENT)?.Count ?? 0;
        var unmarkedCount = bookingGroups.FirstOrDefault(x => x.Attendance == AttendanceStatus.UNMARKED)?.Count ?? 0;
        var activeBookedCount = attendedCount + absentCount + unmarkedCount;

        var r2Pass = 0;
        var r2Fail = 0;
        if (r2RoundId.HasValue)
        {
            var r2Groups = await dbContext.RoundResults
                .AsNoTracking()
                .Where(rr => rr.CampaignRoundId == r2RoundId.Value)
                .GroupBy(rr => rr.Decision)
                .Select(g => new { Decision = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            r2Pass = r2Groups.FirstOrDefault(x => x.Decision == RoundDecision.PASS)?.Count ?? 0;
            r2Fail = r2Groups.FirstOrDefault(x => x.Decision == RoundDecision.FAIL)?.Count ?? 0;
        }

        return new CampaignStatisticsResponse(
            campaignId,
            campaign.Club?.Name ?? string.Empty,
            campaign.Title,
            totalApplications,
            r1Pass,
            r1Fail,
            r1Pending,
            invitedCount,
            activeBookedCount,
            attendedCount,
            absentCount,
            unmarkedCount,
            r2Pass,
            r2Fail,
            BuildRate(r1Pass, totalApplications, "Tổng hồ sơ nộp"),
            BuildRate(activeBookedCount, invitedCount, "Số ứng viên được mời phỏng vấn"),
            BuildRate(attendedCount, activeBookedCount, "Số ứng viên đã đặt lịch"),
            BuildRate(r2Pass, r1Pass, "Số ứng viên đạt vòng 1"),
            BuildRate(r2Pass, totalApplications, "Tổng hồ sơ nộp"));
    }

    private static ConversionRateMetric BuildRate(int numerator, int denominator, string denominatorLabel)
    {
        if (denominator <= 0)
        {
            return new ConversionRateMetric(numerator, 0, denominatorLabel, null, "Chưa có dữ liệu");
        }

        var pct = Math.Round((decimal)numerator * 100m / denominator, 2, MidpointRounding.AwayFromZero);
        return new ConversionRateMetric(numerator, denominator, denominatorLabel, pct, $"{pct:0.##}% ({numerator}/{denominator})");
    }
}
