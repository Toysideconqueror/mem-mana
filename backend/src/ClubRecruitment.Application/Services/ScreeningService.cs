using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Screening;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class ScreeningService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext,
    IApplicantEmailService? emailService = null) : IScreeningService
{
    public async Task<ScreeningResultResponse> RecordScreeningDecisionAsync(
        Guid applicationId,
        RecordScreeningDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Decision))
        {
            throw new BadRequestException("Invalid screening decision.", "INVALID_DECISION");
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

        var screeningRound = await dbContext.CampaignRounds
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.CampaignId == application.CampaignId && r.RoundType == CampaignRoundType.SCREENING,
                cancellationToken)
            ?? throw new NotFoundException("Screening round not found for campaign.", "ROUND_NOT_FOUND");

        var existing = await dbContext.RoundResults
            .FirstOrDefaultAsync(
                rr => rr.ApplicationId == applicationId && rr.CampaignRoundId == screeningRound.Id,
                cancellationToken);

        if (existing is { IsPublished: true })
        {
            throw new ConflictException(
                "Published Round 1 result cannot be edited via internal screening endpoint.",
                "RESULT_ALREADY_PUBLISHED");
        }

        var utcNow = DateTime.UtcNow;
        if (existing is null)
        {
            existing = new RoundResult
            {
                Id = Guid.NewGuid(),
                ApplicationId = applicationId,
                CampaignRoundId = screeningRound.Id,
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

        return new ScreeningResultResponse(
            existing.Id,
            application.Id,
            application.FullName,
            application.StudentCode,
            screeningRound.Id,
            existing.Decision,
            existing.InternalNote,
            existing.DecidedByUserId,
            existing.DecidedAtUtc,
            existing.IsPublished,
            existing.PublishedAtUtc,
            existing.EmailNotificationError);
    }

    public async Task<PublishScreeningSummaryResponse> PublishScreeningResultsAsync(
        Guid campaignId,
        PublishScreeningResultsRequest request,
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

        var utcNow = DateTime.UtcNow;
        var bookingDeadlineUtc = TimeZoneHelper.EnsureUtc(request.BookingDeadlineUtc);
        if (bookingDeadlineUtc <= utcNow)
        {
            throw new BadRequestException("BookingDeadlineUtc must be in the future.", "INVALID_BOOKING_DEADLINE");
        }

        var screeningRound = await dbContext.CampaignRounds
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.CampaignId == campaignId && r.RoundType == CampaignRoundType.SCREENING,
                cancellationToken)
            ?? throw new NotFoundException("Screening round not found.", "ROUND_NOT_FOUND");

        var pendingPublishResults = await dbContext.RoundResults
            .Include(rr => rr.Application)
            .Where(rr => rr.CampaignRoundId == screeningRound.Id
                && !rr.IsPublished
                && (rr.Decision == RoundDecision.PASS || rr.Decision == RoundDecision.FAIL)
                && rr.Application != null)
            .ToListAsync(cancellationToken);

        var existingInvitations = await dbContext.InterviewInvitations
            .Where(i => i.CampaignId == campaignId)
            .ToDictionaryAsync(i => i.ApplicationId, cancellationToken);

        var emailDispatchList = new List<(RoundResult Result, InterviewInvitation? Invitation, string RawToken)>();

        foreach (var result in pendingPublishResults)
        {
            result.IsPublished = true;
            result.PublishedByUserId = actor.Id;
            result.PublishedAtUtc = utcNow;

            var rawToken = ApplicationTokenHelper.GenerateRawToken();
            var tokenHash = ApplicationTokenHelper.ComputeSha256Hex(rawToken);
            dbContext.ApplicationAccessTokens.Add(new ApplicationAccessToken
            {
                Id = Guid.NewGuid(),
                ApplicationId = result.ApplicationId,
                TokenHash = tokenHash,
                ExpiresAtUtc = bookingDeadlineUtc.AddDays(60)
            });

            InterviewInvitation? invitation = null;
            if (result.Decision == RoundDecision.PASS)
            {
                if (!existingInvitations.TryGetValue(result.ApplicationId, out invitation))
                {
                    invitation = new InterviewInvitation
                    {
                        Id = Guid.NewGuid(),
                        ApplicationId = result.ApplicationId,
                        CampaignId = campaignId,
                        BookingDeadlineUtc = bookingDeadlineUtc,
                        Status = InvitationStatus.ACTIVE,
                        InvitedByUserId = actor.Id,
                        InvitedAtUtc = utcNow
                    };
                    dbContext.InterviewInvitations.Add(invitation);
                    existingInvitations[result.ApplicationId] = invitation;
                }
                else
                {
                    invitation.BookingDeadlineUtc = bookingDeadlineUtc;
                    invitation.Status = InvitationStatus.ACTIVE;
                }
            }

            emailDispatchList.Add((result, invitation, rawToken));
        }

        // Persist recruitment decisions & invitations FIRST before sending external emails!
        await dbContext.SaveChangesAsync(cancellationToken);

        var emailSucceeded = 0;
        var emailFailed = 0;
        var clubName = campaign.Club?.Name ?? string.Empty;

        foreach (var (result, invitation, rawToken) in emailDispatchList)
        {
            var app = result.Application!;
            var isPass = result.Decision == RoundDecision.PASS;
            EmailSendOutcome outcome;

            if (emailService is null)
            {
                outcome = new EmailSendOutcome(false, "Email service is not configured.");
            }
            else
            {
                try
                {
                    outcome = await emailService.SendRound1ResultAsync(
                        campaign.ClubId,
                        app.Id,
                        app.Email,
                        app.FullName,
                        clubName,
                        campaign.Title,
                        isPass,
                        isPass ? bookingDeadlineUtc : null,
                        rawToken,
                        deduplicationKey: $"round1-publish:{result.Id}",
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
                result.EmailNotificationError = null;
                if (invitation is not null)
                {
                    invitation.EmailSent = true;
                    invitation.EmailError = null;
                }
            }
            else
            {
                emailFailed++;
                result.EmailNotificationError = outcome.ErrorMessage;
                if (invitation is not null)
                {
                    invitation.EmailSent = false;
                    invitation.EmailError = outcome.ErrorMessage;
                }
            }
        }

        if (emailDispatchList.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var invitedCount = emailDispatchList.Count(x => x.Result.Decision == RoundDecision.PASS);
        var rejectedCount = emailDispatchList.Count(x => x.Result.Decision == RoundDecision.FAIL);

        return new PublishScreeningSummaryResponse(
            campaignId,
            emailDispatchList.Count,
            invitedCount,
            rejectedCount,
            emailSucceeded,
            emailFailed);
    }

    public async Task<IReadOnlyList<ScreeningResultResponse>> GetCampaignScreeningResultsAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var screeningRound = await dbContext.CampaignRounds
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.CampaignId == campaignId && r.RoundType == CampaignRoundType.SCREENING,
                cancellationToken)
            ?? throw new NotFoundException("Screening round not found.", "ROUND_NOT_FOUND");

        return await dbContext.RoundResults
            .AsNoTracking()
            .Where(rr => rr.CampaignRoundId == screeningRound.Id && rr.Application != null)
            .OrderByDescending(rr => rr.DecidedAtUtc)
            .Select(rr => new ScreeningResultResponse(
                rr.Id,
                rr.ApplicationId,
                rr.Application!.FullName,
                rr.Application.StudentCode,
                rr.CampaignRoundId,
                rr.Decision,
                rr.InternalNote,
                rr.DecidedByUserId,
                rr.DecidedAtUtc,
                rr.IsPublished,
                rr.PublishedAtUtc,
                rr.EmailNotificationError))
            .ToListAsync(cancellationToken);
    }
}
