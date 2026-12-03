using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.DTOs.Results;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Application.Services;

public sealed class ResultService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IResultService
{
    // Public outcome labels returned to applicants (the frontend localizes them).
    internal const string OutcomePending = "Pending";
    internal const string OutcomePassed = "Passed";
    internal const string OutcomeFailed = "Failed";
    internal const string OutcomeNotReached = "NotReached";
    internal const string DecisionAccepted = "Accepted";
    internal const string DecisionRejected = "Rejected";

    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<ApplicationDto> DecideRound1Async(Guid applicationId, Round1DecisionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var application = await LoadManagedApplicationAsync(applicationId, cancellationToken);
        if (application.Status != ApplicationStatus.Round1Booked)
        {
            throw new ConflictException(
                $"Round 1 can only be decided for applications in status {ApplicationStatus.Round1Booked} (current: {application.Status}).");
        }

        application.Status = request.Passed ? ApplicationStatus.Round1Passed : ApplicationStatus.Round1Failed;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToApplicationDto(application);
    }

    public async Task<ApplicationDto> DecideFinalAsync(Guid applicationId, FinalDecisionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var application = await LoadManagedApplicationAsync(applicationId, cancellationToken);
        if (application.Status != ApplicationStatus.Round2Booked)
        {
            throw new ConflictException(
                $"The final decision can only be made for applications in status {ApplicationStatus.Round2Booked} (current: {application.Status}).");
        }

        application.Status = request.Accepted ? ApplicationStatus.Accepted : ApplicationStatus.Rejected;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ToApplicationDto(application);
    }

    public async Task<CampaignFunnelDto> GetCampaignFunnelAsync(Guid campaignId, CancellationToken cancellationToken = default)
    {
        var campaign = await _dbContext.Campaigns
            .AsNoTracking()
            .Where(c => c.Id == campaignId)
            .Select(c => new { c.Id, c.Title, c.ClubId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Campaign not found.");

        EnsureManagerOrAdminForClub(campaign.ClubId);

        var applications = await _dbContext.Applications
            .AsNoTracking()
            .Where(a => a.CampaignId == campaignId)
            .Select(a => new
            {
                a.Status,
                ReachedRound2 = a.Bookings.Any(b => b.RoundNumber == 2 && b.Status == BookingStatus.Active)
            })
            .ToListAsync(cancellationToken);

        // Cumulative funnel: each stage counts every application that has reached it,
        // including those that moved further. Rejected splits by whether round 2 was reached
        // (final rejection) or not (rejected at screening).
        var stages = applications
            .Select(a => FunnelStageOf(a.Status, a.ReachedRound2))
            .ToList();

        return new CampaignFunnelDto(
            campaign.Id,
            campaign.Title,
            TotalSubmitted: stages.Count,
            ApprovedForRound1: stages.Count(s => s >= FunnelStage.ApprovedForRound1),
            Round1Booked: stages.Count(s => s >= FunnelStage.Round1Booked),
            Round1Passed: stages.Count(s => s >= FunnelStage.Round1Passed),
            Round1Failed: applications.Count(a => a.Status == ApplicationStatus.Round1Failed),
            Round2Booked: stages.Count(s => s >= FunnelStage.Round2Booked),
            Accepted: applications.Count(a => a.Status == ApplicationStatus.Accepted),
            Rejected: applications.Count(a => a.Status == ApplicationStatus.Rejected));
    }

    public async Task<ApplicantResultDto> GetApplicantPublicResultAsync(Guid applicationId, CancellationToken cancellationToken = default)
    {
        var application = await _dbContext.Applications
            .AsNoTracking()
            .Where(a => a.Id == applicationId)
            .Select(a => new
            {
                a.Id,
                a.ApplicantId,
                a.CampaignId,
                CampaignTitle = a.Campaign.Title,
                a.Campaign.ClubId,
                a.Status,
                ReachedRound2 = a.Bookings.Any(b => b.RoundNumber == 2 && b.Status == BookingStatus.Active)
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Application not found.");

        switch (_currentUser.Role)
        {
            case UserRole.Applicant when application.ApplicantId == _currentUser.UserId:
            case UserRole.Admin:
                break;
            case UserRole.ClubManager:
                EnsureManagerOrAdminForClub(application.ClubId);
                break;
            default:
                throw new ForbiddenException("You are not allowed to view this result.");
        }

        var (round1, round2, final) = PublicOutcomesOf(application.Status, application.ReachedRound2);

        // Deliberately built only from the application status: no scores or internal notes are read here.
        return new ApplicantResultDto(
            application.Id,
            application.CampaignId,
            application.CampaignTitle,
            application.Status,
            round1,
            round2,
            final);
    }

    private async Task<ApplicationEntity> LoadManagedApplicationAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var application = await _dbContext.Applications
            .Include(a => a.Campaign).ThenInclude(c => c.Club)
            .Include(a => a.Applicant)
            .SingleOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application not found.");

        EnsureManagerOrAdminForClub(application.Campaign.ClubId);
        return application;
    }

    private void EnsureManagerOrAdminForClub(Guid clubId)
    {
        switch (_currentUser.Role)
        {
            case UserRole.Admin:
                return;
            case UserRole.ClubManager when _currentUser.ClubId == clubId:
                return;
            case UserRole.ClubManager:
                throw new ForbiddenException("You can only manage results of your own club.");
            default:
                throw new ForbiddenException("Only club managers and admins can manage results.");
        }
    }

    private enum FunnelStage
    {
        Submitted = 0,
        ApprovedForRound1 = 1,
        Round1Booked = 2,
        Round1Passed = 3,
        Round2Booked = 4
    }

    private static FunnelStage FunnelStageOf(ApplicationStatus status, bool reachedRound2) => status switch
    {
        ApplicationStatus.Submitted => FunnelStage.Submitted,
        ApplicationStatus.ApprovedForRound1 => FunnelStage.ApprovedForRound1,
        ApplicationStatus.Round1Booked => FunnelStage.Round1Booked,
        ApplicationStatus.Round1Failed => FunnelStage.Round1Booked,
        ApplicationStatus.Round1Passed => FunnelStage.Round1Passed,
        ApplicationStatus.Round2Booked => FunnelStage.Round2Booked,
        ApplicationStatus.Accepted => FunnelStage.Round2Booked,
        ApplicationStatus.Rejected => reachedRound2 ? FunnelStage.Round2Booked : FunnelStage.Submitted,
        _ => FunnelStage.Submitted
    };

    private static (string Round1, string Round2, string Final) PublicOutcomesOf(ApplicationStatus status, bool reachedRound2) => status switch
    {
        ApplicationStatus.Submitted or ApplicationStatus.ApprovedForRound1 or ApplicationStatus.Round1Booked
            => (OutcomePending, OutcomeNotReached, OutcomePending),
        ApplicationStatus.Round1Failed => (OutcomeFailed, OutcomeNotReached, DecisionRejected),
        ApplicationStatus.Round1Passed or ApplicationStatus.Round2Booked => (OutcomePassed, OutcomePending, OutcomePending),
        ApplicationStatus.Accepted => (OutcomePassed, OutcomePassed, DecisionAccepted),
        ApplicationStatus.Rejected when reachedRound2 => (OutcomePassed, OutcomeFailed, DecisionRejected),
        ApplicationStatus.Rejected => (OutcomeNotReached, OutcomeNotReached, DecisionRejected),
        _ => (OutcomePending, OutcomePending, OutcomePending)
    };

    private static ApplicationDto ToApplicationDto(ApplicationEntity application) => new(
        application.Id,
        application.CampaignId,
        application.Campaign.Title,
        application.Campaign.ClubId,
        application.Campaign.Club.Name,
        application.ApplicantId,
        application.Applicant.FullName,
        application.Applicant.Email,
        application.Applicant.StudentCode,
        application.Motivation,
        application.PortfolioUrl,
        application.Status,
        application.CreatedAtUtc);
}
