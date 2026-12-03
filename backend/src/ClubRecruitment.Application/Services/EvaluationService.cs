using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class EvaluationService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IEvaluationService
{
    private const decimal MinScore = 0m;
    private const decimal MaxScore = 10m;
    private const int MaxInternalNotesLength = 4000; // Matches HasMaxLength(4000) in AppDbContext.

    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<EvaluationPrivateDto> SubmitAsync(SubmitEvaluationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_currentUser.Role != UserRole.Interviewer)
        {
            throw new ForbiddenException("Only interviewers can submit evaluations.");
        }

        ValidateScore(nameof(request.CommunicationScore), request.CommunicationScore);
        ValidateScore(nameof(request.TechnicalScore), request.TechnicalScore);
        ValidateScore(nameof(request.CultureFitScore), request.CultureFitScore);

        var internalNotes = request.InternalNotes?.Trim() ?? string.Empty;
        if (internalNotes.Length > MaxInternalNotesLength)
        {
            throw new BadRequestException($"InternalNotes must be at most {MaxInternalNotesLength} characters.");
        }

        var interviewerId = _currentUser.UserId;

        var slot = await _dbContext.InterviewSlots
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == request.InterviewSlotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.");

        // Check assignment before application existence so unassigned interviewers cannot probe application ids (403, not 404).
        var isAssigned = await _dbContext.InterviewerAssignments
            .AnyAsync(a => a.InterviewSlotId == slot.Id && a.InterviewerId == interviewerId, cancellationToken);
        if (!isAssigned)
        {
            throw new ForbiddenException("You are not assigned to this interview slot.");
        }

        var applicationExists = await _dbContext.Applications
            .AnyAsync(a => a.Id == request.ApplicationId && a.CampaignId == slot.CampaignId, cancellationToken);
        if (!applicationExists)
        {
            throw new NotFoundException("Application not found for this interview slot's campaign.");
        }

        var hasActiveBooking = await _dbContext.Bookings
            .AnyAsync(b => b.ApplicationId == request.ApplicationId
                && b.InterviewSlotId == slot.Id
                && b.Status == BookingStatus.Active, cancellationToken);
        if (!hasActiveBooking)
        {
            throw new ForbiddenException("This application has no active booking in the given interview slot.");
        }

        var totalScore = Math.Round(
            (request.CommunicationScore + request.TechnicalScore + request.CultureFitScore) / 3m, 2);

        var evaluation = await _dbContext.Evaluations
            .SingleOrDefaultAsync(e => e.ApplicationId == request.ApplicationId
                && e.InterviewerId == interviewerId
                && e.RoundNumber == slot.RoundNumber, cancellationToken);

        if (evaluation is null)
        {
            evaluation = new Evaluation
            {
                Id = Guid.NewGuid(),
                ApplicationId = request.ApplicationId,
                InterviewerId = interviewerId,
                RoundNumber = slot.RoundNumber
            };
            _dbContext.Evaluations.Add(evaluation);
        }

        evaluation.InterviewSlotId = slot.Id;
        evaluation.CommunicationScore = request.CommunicationScore;
        evaluation.TechnicalScore = request.TechnicalScore;
        evaluation.CultureFitScore = request.CultureFitScore;
        evaluation.TotalScore = totalScore;
        evaluation.Recommendation = request.Recommendation;
        evaluation.InternalNotes = internalNotes;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var interviewerName = await _dbContext.Users
            .Where(u => u.Id == interviewerId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        return ToPrivateDto(evaluation, interviewerName);
    }

    public async Task<IReadOnlyList<EvaluationPrivateDto>> ListByApplicationAsync(Guid applicationId, int? roundNumber = null, CancellationToken cancellationToken = default)
    {
        ValidateRoundFilter(roundNumber);

        var application = await _dbContext.Applications
            .AsNoTracking()
            .Where(a => a.Id == applicationId)
            .Select(a => new { a.Id, a.Campaign.ClubId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Application not found.");

        List<Guid>? authorizedSlotIds = null;
        switch (_currentUser.Role)
        {
            case UserRole.Admin:
                break;
            case UserRole.ClubManager:
                EnsureSameClub(application.ClubId);
                break;
            case UserRole.Interviewer:
                authorizedSlotIds = await GetInterviewerAuthorizedSlotIdsAsync(applicationId, roundNumber, cancellationToken);
                break;
            default:
                throw new ForbiddenException("You are not allowed to view evaluations.");
        }

        var query = _dbContext.Evaluations
            .AsNoTracking()
            .Where(e => e.ApplicationId == applicationId);
        if (roundNumber is not null)
        {
            query = query.Where(e => e.RoundNumber == roundNumber);
        }

        if (authorizedSlotIds is not null)
        {
            // Interviewers only see evaluations (their own and co-interviewers') of slots they are assigned to
            // and in which the application currently holds an active booking — never other rounds or old slots.
            query = query.Where(e => authorizedSlotIds.Contains(e.InterviewSlotId));
        }

        var rows = await query
            .Select(e => new { Evaluation = e, InterviewerName = e.Interviewer.FullName })
            .ToListAsync(cancellationToken);

        return rows
            .OrderBy(r => r.Evaluation.RoundNumber)
            .ThenBy(r => r.InterviewerName, StringComparer.Ordinal)
            .Select(r => ToPrivateDto(r.Evaluation, r.InterviewerName))
            .ToList();
    }

    public async Task<IReadOnlyList<EvaluationSummaryRowDto>> ListByCampaignAsync(Guid campaignId, int? roundNumber = null, CancellationToken cancellationToken = default)
    {
        ValidateRoundFilter(roundNumber);

        var campaign = await _dbContext.Campaigns
            .AsNoTracking()
            .Where(c => c.Id == campaignId)
            .Select(c => new { c.Id, c.ClubId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Campaign not found.");

        switch (_currentUser.Role)
        {
            case UserRole.Admin:
                break;
            case UserRole.ClubManager:
                EnsureSameClub(campaign.ClubId);
                break;
            default:
                throw new ForbiddenException("You are not allowed to view campaign evaluations.");
        }

        var evaluationQuery = _dbContext.Evaluations
            .AsNoTracking()
            .Where(e => e.Application.CampaignId == campaignId);
        if (roundNumber is not null)
        {
            evaluationQuery = evaluationQuery.Where(e => e.RoundNumber == roundNumber);
        }

        var evaluations = await evaluationQuery
            .Select(e => new
            {
                Evaluation = e,
                InterviewerName = e.Interviewer.FullName,
                ApplicantName = e.Application.Applicant.FullName,
                ApplicantEmail = e.Application.Applicant.Email,
                ApplicationStatus = e.Application.Status
            })
            .ToListAsync(cancellationToken);

        // Aggregate in memory: decimal aggregates are not portable across providers (e.g. SQLite in tests).
        return evaluations
            .GroupBy(x => new { x.Evaluation.ApplicationId, x.Evaluation.RoundNumber })
            .Select(group =>
            {
                var first = group.First();
                var dtos = group
                    .OrderBy(x => x.InterviewerName, StringComparer.Ordinal)
                    .Select(x => ToPrivateDto(x.Evaluation, x.InterviewerName))
                    .ToList();
                return new EvaluationSummaryRowDto(
                    group.Key.ApplicationId,
                    first.ApplicantName,
                    first.ApplicantEmail,
                    first.ApplicationStatus,
                    group.Key.RoundNumber,
                    dtos.Count,
                    Math.Round(dtos.Average(d => d.TotalScore), 2),
                    dtos);
            })
            .OrderBy(r => r.RoundNumber)
            .ThenByDescending(r => r.AverageTotalScore)
            .ThenBy(r => r.ApplicantName, StringComparer.Ordinal)
            .ToList();
    }

    private async Task<List<Guid>> GetInterviewerAuthorizedSlotIdsAsync(Guid applicationId, int? roundNumber, CancellationToken cancellationToken)
    {
        var interviewerId = _currentUser.UserId;

        // Slots the interviewer is assigned to in which this application holds an ACTIVE booking
        // (cancelled / rescheduled bookings grant nothing), limited to the requested round if given.
        var slotIds = await _dbContext.Bookings
            .Where(b => b.ApplicationId == applicationId
                && b.Status == BookingStatus.Active
                && (roundNumber == null || b.RoundNumber == roundNumber))
            .Where(b => _dbContext.InterviewerAssignments
                .Any(a => a.InterviewSlotId == b.InterviewSlotId && a.InterviewerId == interviewerId))
            .Select(b => b.InterviewSlotId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (slotIds.Count == 0)
        {
            throw new ForbiddenException("You are not assigned to an interview slot for this application.");
        }

        return slotIds;
    }

    private void EnsureSameClub(Guid clubId)
    {
        if (_currentUser.ClubId != clubId)
        {
            throw new ForbiddenException("You can only access data of your own club.");
        }
    }

    private static void ValidateScore(string name, decimal score)
    {
        if (score < MinScore || score > MaxScore)
        {
            throw new BadRequestException($"{name} must be between {MinScore} and {MaxScore}.");
        }
    }

    private static void ValidateRoundFilter(int? roundNumber)
    {
        if (roundNumber is not null and not (1 or 2))
        {
            throw new BadRequestException("roundNumber must be 1 or 2.");
        }
    }

    private static EvaluationPrivateDto ToPrivateDto(Evaluation evaluation, string interviewerName) => new(
        evaluation.Id,
        evaluation.ApplicationId,
        evaluation.InterviewSlotId,
        evaluation.InterviewerId,
        interviewerName,
        evaluation.RoundNumber,
        evaluation.CommunicationScore,
        evaluation.TechnicalScore,
        evaluation.CultureFitScore,
        evaluation.TotalScore,
        evaluation.Recommendation,
        evaluation.InternalNotes,
        evaluation.UpdatedAtUtc ?? evaluation.CreatedAtUtc);
}
