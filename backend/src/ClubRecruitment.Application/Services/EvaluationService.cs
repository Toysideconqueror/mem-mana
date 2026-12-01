using System.Text;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Evaluations;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class EvaluationService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext) : IEvaluationService
{
    public async Task<EvaluationCriterionResponse> CreateCriterionAsync(
        Guid campaignId,
        CreateEvaluationCriterionRequest request,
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

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new BadRequestException("Criterion name is required.", "CRITERION_NAME_REQUIRED");
        }

        if (request.MinScore < 0 || request.MinScore >= request.MaxScore)
        {
            throw new BadRequestException("MinScore must be >= 0 and strictly less than MaxScore.", "INVALID_CRITERION_RANGE");
        }

        if (request.Weight <= 0)
        {
            throw new BadRequestException("Criterion weight must be greater than 0.", "INVALID_CRITERION_WEIGHT");
        }

        var criterion = new EvaluationCriterion
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            MinScore = request.MinScore,
            MaxScore = request.MaxScore,
            Weight = request.Weight,
            DisplayOrder = request.DisplayOrder,
            IsActive = true
        };

        dbContext.EvaluationCriteria.Add(criterion);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new EvaluationCriterionResponse(
            criterion.Id,
            criterion.CampaignId,
            criterion.Name,
            criterion.Description,
            criterion.MinScore,
            criterion.MaxScore,
            criterion.Weight,
            criterion.DisplayOrder,
            criterion.IsActive);
    }

    public async Task<IReadOnlyList<EvaluationCriterionResponse>> GetCampaignCriteriaAsync(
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
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER, ClubRole.INTERVIEWER],
            cancellationToken);

        return await dbContext.EvaluationCriteria
            .AsNoTracking()
            .Where(c => c.CampaignId == campaignId && c.IsActive)
            .OrderBy(c => c.DisplayOrder)
            .Select(c => new EvaluationCriterionResponse(
                c.Id,
                c.CampaignId,
                c.Name,
                c.Description,
                c.MinScore,
                c.MaxScore,
                c.Weight,
                c.DisplayOrder,
                c.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<InterviewEvaluationResponse> SaveEvaluationAsync(
        UpsertEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        var application = await dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Campaign)
            .FirstOrDefaultAsync(a => a.Id == request.ApplicationId, cancellationToken)
            ?? throw new NotFoundException("Application not found.", "APPLICATION_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            application.Campaign!.ClubId,
            [ClubRole.INTERVIEWER],
            cancellationToken);

        var activeBooking = await dbContext.InterviewBookings
            .AsNoTracking()
            .FirstOrDefaultAsync(
                b => b.ApplicationId == application.Id && b.Status == BookingStatus.ACTIVE,
                cancellationToken)
            ?? throw new BadRequestException("Applicant does not have an active interview booking.", "NO_ACTIVE_BOOKING");

        var isAssigned = await dbContext.InterviewAssignments
            .AsNoTracking()
            .AnyAsync(
                ia => ia.InterviewerUserId == actor.Id
                    && ia.IsActive
                    && (ia.ApplicationId == application.Id
                        || (ia.SlotId == activeBooking.SlotId && ia.ApplicationId == null)),
                cancellationToken);

        if (!isAssigned)
        {
            throw new ForbiddenException("You are not assigned to evaluate this applicant.", "INTERVIEWER_NOT_ASSIGNED");
        }

        var criteriaMap = await LoadCampaignCriteriaMapAsync(application.CampaignId, cancellationToken);
        ValidateScores(request.Details, criteriaMap, out var totalWeighted);

        var existing = await dbContext.InterviewEvaluations
            .Include(e => e.Details)
            .FirstOrDefaultAsync(
                e => e.ApplicationId == application.Id && e.InterviewerUserId == actor.Id,
                cancellationToken);

        if (existing is { Status: EvaluationStatus.SUBMITTED })
        {
            throw new ConflictException("Submitted evaluation cannot be modified.", "EVALUATION_ALREADY_SUBMITTED");
        }

        var utcNow = DateTime.UtcNow;
        if (existing is null)
        {
            existing = new InterviewEvaluation
            {
                Id = Guid.NewGuid(),
                ApplicationId = application.Id,
                SlotId = activeBooking.SlotId,
                InterviewerUserId = actor.Id,
                OverallComment = request.OverallComment?.Trim(),
                TotalWeightedScore = totalWeighted,
                Status = request.Submit ? EvaluationStatus.SUBMITTED : EvaluationStatus.DRAFT,
                SubmittedAtUtc = request.Submit ? utcNow : null,
                Details = request.Details.Select(d => new EvaluationDetail
                {
                    Id = Guid.NewGuid(),
                    CriterionId = d.CriterionId,
                    Score = d.Score,
                    Comment = d.Comment?.Trim()
                }).ToList()
            };
            dbContext.InterviewEvaluations.Add(existing);
        }
        else
        {
            existing.OverallComment = request.OverallComment?.Trim();
            existing.TotalWeightedScore = totalWeighted;
            existing.Status = request.Submit ? EvaluationStatus.SUBMITTED : EvaluationStatus.DRAFT;
            existing.SubmittedAtUtc = request.Submit ? utcNow : null;

            dbContext.EvaluationDetails.RemoveRange(existing.Details);
            var newDetails = request.Details.Select(d => new EvaluationDetail
            {
                Id = Guid.NewGuid(),
                EvaluationId = existing.Id,
                CriterionId = d.CriterionId,
                Score = d.Score,
                Comment = d.Comment?.Trim()
            }).ToList();
            dbContext.EvaluationDetails.AddRange(newDetails);
            existing.Details = newDetails;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponse(existing, application.FullName, application.StudentCode, actor.FullName, criteriaMap);
    }

    public async Task<InterviewEvaluationResponse> UpdateEvaluationByIdAsync(
        Guid evaluationId,
        UpdateEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        var evaluation = await dbContext.InterviewEvaluations
            .Include(e => e.Application)
                .ThenInclude(a => a!.Campaign)
            .Include(e => e.Details)
            .FirstOrDefaultAsync(e => e.Id == evaluationId, cancellationToken)
            ?? throw new NotFoundException("Evaluation not found.", "EVALUATION_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireActiveStaffAsync(dbContext, currentUserContext, cancellationToken);

        if (evaluation.InterviewerUserId != actor.Id)
        {
            throw new ForbiddenException("You cannot edit another interviewer's evaluation sheet.", "CANNOT_EDIT_OTHER_EVALUATION");
        }

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            evaluation.Application!.Campaign!.ClubId,
            [ClubRole.INTERVIEWER],
            cancellationToken);

        if (evaluation.Status == EvaluationStatus.SUBMITTED)
        {
            throw new ConflictException("Submitted evaluation cannot be modified.", "EVALUATION_ALREADY_SUBMITTED");
        }

        var criteriaMap = await LoadCampaignCriteriaMapAsync(evaluation.Application.CampaignId, cancellationToken);
        ValidateScores(request.Details, criteriaMap, out var totalWeighted);

        evaluation.OverallComment = request.OverallComment?.Trim();
        evaluation.TotalWeightedScore = totalWeighted;
        if (request.Submit)
        {
            evaluation.Status = EvaluationStatus.SUBMITTED;
            evaluation.SubmittedAtUtc = DateTime.UtcNow;
        }

        dbContext.EvaluationDetails.RemoveRange(evaluation.Details);
        var newDetails = request.Details.Select(d => new EvaluationDetail
        {
            Id = Guid.NewGuid(),
            EvaluationId = evaluation.Id,
            CriterionId = d.CriterionId,
            Score = d.Score,
            Comment = d.Comment?.Trim()
        }).ToList();
        dbContext.EvaluationDetails.AddRange(newDetails);
        evaluation.Details = newDetails;

        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponse(
            evaluation,
            evaluation.Application.FullName,
            evaluation.Application.StudentCode,
            actor.FullName,
            criteriaMap);
    }

    public async Task<IReadOnlyList<InterviewEvaluationResponse>> GetApplicationEvaluationsAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        var application = await dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Campaign)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application not found.", "APPLICATION_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            application.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER, ClubRole.INTERVIEWER],
            cancellationToken);

        var criteriaMap = await LoadCampaignCriteriaMapAsync(application.CampaignId, cancellationToken);

        var evaluations = await dbContext.InterviewEvaluations
            .AsNoTracking()
            .Include(e => e.Interviewer)
            .Include(e => e.Details)
            .Where(e => e.ApplicationId == applicationId)
            .ToListAsync(cancellationToken);

        var permitted = await EvaluationVisibilityFilter.FilterPermittedEvaluationsAsync(
            dbContext,
            actor,
            application.Campaign.ClubId,
            application.CampaignId,
            evaluations,
            cancellationToken);

        return permitted
            .Select(e => MapToResponse(
                e,
                application.FullName,
                application.StudentCode,
                e.Interviewer?.FullName ?? string.Empty,
                criteriaMap))
            .ToList();
    }

    public async Task<EvaluationViewPermissionResponse> GrantViewPermissionAsync(
        GrantEvaluationViewPermissionRequest request,
        CancellationToken cancellationToken = default)
    {
        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CampaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER],
            cancellationToken);

        var viewer = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.ViewerUserId && u.IsActive, cancellationToken)
            ?? throw new NotFoundException("Viewer staff account not found.", "STAFF_NOT_FOUND");

        var viewerRoles = await StaffPermissionGuard.GetActiveClubRolesAsync(
            dbContext,
            viewer,
            campaign.ClubId,
            cancellationToken);

        if (!viewerRoles.Contains(ClubRole.RECRUITER) && !viewerRoles.Contains(ClubRole.INTERVIEWER))
        {
            throw new BadRequestException("Viewer must hold an active RECRUITER or INTERVIEWER role in this club.", "INVALID_VIEWER_ROLE");
        }

        var grant = new EvaluationViewPermission
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            ViewerUserId = viewer.Id,
            SlotId = request.SlotId,
            EvaluationId = request.EvaluationId,
            GrantedByUserId = actor.Id,
            GrantedAtUtc = DateTime.UtcNow,
            IsActive = true
        };

        dbContext.EvaluationViewPermissions.Add(grant);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new EvaluationViewPermissionResponse(
            grant.Id,
            grant.CampaignId,
            grant.ViewerUserId,
            grant.SlotId,
            grant.EvaluationId,
            grant.IsActive,
            grant.GrantedAtUtc);
    }

    public async Task RevokeViewPermissionAsync(Guid viewPermissionId, CancellationToken cancellationToken = default)
    {
        var grant = await dbContext.EvaluationViewPermissions
            .Include(g => g.Campaign)
            .FirstOrDefaultAsync(g => g.Id == viewPermissionId, cancellationToken)
            ?? throw new NotFoundException("Evaluation view permission not found.", "VIEW_PERMISSION_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            grant.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER],
            cancellationToken);

        if (grant.IsActive)
        {
            grant.IsActive = false;
            grant.RevokedAtUtc = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<string> ExportCampaignEvaluationsCsvAsync(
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
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER, ClubRole.INTERVIEWER],
            cancellationToken);

        var allEvaluations = await dbContext.InterviewEvaluations
            .AsNoTracking()
            .Include(e => e.Application)
            .Include(e => e.Interviewer)
            .Include(e => e.Details)
            .Where(e => e.Application != null && e.Application.CampaignId == campaignId)
            .OrderBy(e => e.Application!.StudentCode)
            .ToListAsync(cancellationToken);

        // Apply the EXACT same comment visibility filter to export!
        var permitted = await EvaluationVisibilityFilter.FilterPermittedEvaluationsAsync(
            dbContext,
            actor,
            campaign.ClubId,
            campaignId,
            allEvaluations,
            cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("StudentCode,ApplicantFullName,InterviewerFullName,Status,TotalWeightedScore,OverallComment");

        foreach (var e in permitted)
        {
            sb.Append(EscapeCsv(e.Application?.StudentCode))
                .Append(',')
                .Append(EscapeCsv(e.Application?.FullName))
                .Append(',')
                .Append(EscapeCsv(e.Interviewer?.FullName))
                .Append(',')
                .Append(e.Status)
                .Append(',')
                .Append(e.TotalWeightedScore)
                .Append(',')
                .AppendLine(EscapeCsv(e.OverallComment));
        }

        return sb.ToString();
    }

    private static string EscapeCsv(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var escaped = input.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }

    private async Task<Dictionary<Guid, EvaluationCriterion>> LoadCampaignCriteriaMapAsync(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        return await dbContext.EvaluationCriteria
            .AsNoTracking()
            .Where(c => c.CampaignId == campaignId && c.IsActive)
            .ToDictionaryAsync(c => c.Id, cancellationToken);
    }

    private static void ValidateScores(
        IReadOnlyList<EvaluationScoreItemRequest> details,
        Dictionary<Guid, EvaluationCriterion> criteriaMap,
        out decimal totalWeighted)
    {
        if (details is null || details.Count == 0)
        {
            throw new BadRequestException("At least one criterion score is required.", "EMPTY_EVALUATION_DETAILS");
        }

        if (details.Select(d => d.CriterionId).Distinct().Count() != details.Count)
        {
            throw new BadRequestException("Duplicate criterion entries in evaluation.", "DUPLICATE_CRITERION_SCORE");
        }

        totalWeighted = 0m;
        foreach (var item in details)
        {
            if (!criteriaMap.TryGetValue(item.CriterionId, out var criterion))
            {
                throw new BadRequestException("Invalid criterion for this campaign.", "INVALID_CRITERION");
            }

            if (item.Score < criterion.MinScore || item.Score > criterion.MaxScore)
            {
                throw new BadRequestException(
                    $"Score for '{criterion.Name}' must be between {criterion.MinScore} and {criterion.MaxScore}.",
                    "SCORE_OUT_OF_RANGE");
            }

            totalWeighted += Math.Round(item.Score * criterion.Weight, 2, MidpointRounding.AwayFromZero);
        }
    }

    private static InterviewEvaluationResponse MapToResponse(
        InterviewEvaluation e,
        string applicantFullName,
        string studentCode,
        string interviewerFullName,
        Dictionary<Guid, EvaluationCriterion> criteriaMap) => new(
        e.Id,
        e.ApplicationId,
        applicantFullName,
        studentCode,
        e.SlotId,
        e.InterviewerUserId,
        interviewerFullName,
        e.Status,
        e.TotalWeightedScore,
        e.OverallComment,
        e.SubmittedAtUtc,
        e.Details.Select(d =>
        {
            var c = criteriaMap.GetValueOrDefault(d.CriterionId);
            return new EvaluationDetailResponse(
                d.CriterionId,
                c?.Name ?? string.Empty,
                d.Score,
                c?.Weight ?? 1m,
                d.Comment);
        }).ToList());
}
