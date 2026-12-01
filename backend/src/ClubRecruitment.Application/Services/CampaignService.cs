using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class CampaignService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext) : ICampaignService
{
    public static string BuildConfirmationText(string clubName) =>
        $"I understand and accept the challenges and requirements of the {clubName} recruitment process.";

    public async Task<ManagedCampaignResponse> CreateDraftAsync(
        CreateCampaignRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            request.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var club = await dbContext.Clubs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.ClubId && c.IsActive, cancellationToken)
            ?? throw new NotFoundException("Club not found.", "CLUB_NOT_FOUND");

        ValidateCampaignFields(request.Title, request.OpenAtUtc, request.CloseAtUtc, out var openUtc, out var closeUtc);

        var campaignId = Guid.NewGuid();
        var campaign = new RecruitmentCampaign
        {
            Id = campaignId,
            ClubId = club.Id,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Requirements = request.Requirements?.Trim(),
            OpenAtUtc = openUtc,
            CloseAtUtc = closeUtc,
            Status = CampaignStatus.DRAFT,
            TermsVersion = "v1",
            CreatedByUserId = actor.Id,
            Rounds =
            [
                new CampaignRound
                {
                    Id = Guid.NewGuid(),
                    CampaignId = campaignId,
                    RoundType = CampaignRoundType.SCREENING,
                    RoundOrder = 1,
                    Title = "Round 1: Application Screening",
                    Description = request.ScreeningDescription?.Trim()
                },
                new CampaignRound
                {
                    Id = Guid.NewGuid(),
                    CampaignId = campaignId,
                    RoundType = CampaignRoundType.INTERVIEW,
                    RoundOrder = 2,
                    Title = "Round 2: Interview",
                    Description = request.InterviewDescription?.Trim()
                }
            ]
        };

        dbContext.RecruitmentCampaigns.Add(campaign);
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapManagedResponse(campaign, club.Name);
    }

    public async Task<ManagedCampaignResponse> UpdateCampaignAsync(
        Guid campaignId,
        UpdateCampaignRequest request,
        CancellationToken cancellationToken = default)
    {
        var campaign = await LoadCampaignWithClubAndRoundsAsync(campaignId, cancellationToken);

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (campaign.Status is CampaignStatus.CLOSED or CampaignStatus.CANCELLED)
        {
            throw new ConflictException("Closed or cancelled campaigns cannot be edited.", "CAMPAIGN_NOT_EDITABLE");
        }

        ValidateCampaignFields(request.Title, request.OpenAtUtc, request.CloseAtUtc, out var openUtc, out var closeUtc);

        campaign.Title = request.Title.Trim();
        campaign.Description = request.Description?.Trim();
        campaign.Requirements = request.Requirements?.Trim();
        campaign.OpenAtUtc = openUtc;
        campaign.CloseAtUtc = closeUtc;

        var screening = campaign.Rounds.FirstOrDefault(r => r.RoundType == CampaignRoundType.SCREENING);
        if (screening is not null && request.ScreeningDescription is not null)
        {
            screening.Description = request.ScreeningDescription.Trim();
        }

        var interview = campaign.Rounds.FirstOrDefault(r => r.RoundType == CampaignRoundType.INTERVIEW);
        if (interview is not null && request.InterviewDescription is not null)
        {
            interview.Description = request.InterviewDescription.Trim();
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapManagedResponse(campaign, campaign.Club!.Name);
    }

    public async Task<ManagedCampaignResponse> PublishCampaignAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await LoadCampaignWithClubAndRoundsAsync(campaignId, cancellationToken);

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (campaign.Status != CampaignStatus.DRAFT)
        {
            throw new ConflictException("Only draft campaigns can be published.", "INVALID_CAMPAIGN_TRANSITION");
        }

        if (campaign.OpenAtUtc >= campaign.CloseAtUtc)
        {
            throw new BadRequestException("OpenAtUtc must be earlier than CloseAtUtc.", "INVALID_CAMPAIGN_WINDOW");
        }

        campaign.Status = CampaignStatus.PUBLISHED;
        campaign.PublishedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapManagedResponse(campaign, campaign.Club!.Name);
    }

    public async Task<ManagedCampaignResponse> CloseCampaignAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await LoadCampaignWithClubAndRoundsAsync(campaignId, cancellationToken);

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (campaign.Status != CampaignStatus.PUBLISHED)
        {
            throw new ConflictException("Only published campaigns can be closed.", "INVALID_CAMPAIGN_TRANSITION");
        }

        campaign.Status = CampaignStatus.CLOSED;
        campaign.ClosedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapManagedResponse(campaign, campaign.Club!.Name);
    }

    public async Task<ManagedCampaignResponse> CancelCampaignAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await LoadCampaignWithClubAndRoundsAsync(campaignId, cancellationToken);

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (campaign.Status is CampaignStatus.CLOSED or CampaignStatus.CANCELLED)
        {
            throw new ConflictException("Campaign cannot be cancelled in its current state.", "INVALID_CAMPAIGN_TRANSITION");
        }

        campaign.Status = CampaignStatus.CANCELLED;
        campaign.CancelledAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapManagedResponse(campaign, campaign.Club!.Name);
    }

    public async Task<IReadOnlyList<ManagedCampaignResponse>> GetManagedCampaignsAsync(
        Guid? clubId = null,
        CancellationToken cancellationToken = default)
    {
        var actor = await StaffPermissionGuard.RequireActiveStaffAsync(dbContext, currentUserContext, cancellationToken);
        var accessibleClubIds = await StaffPermissionGuard.GetAccessibleClubIdsAsync(dbContext, actor, cancellationToken);

        if (clubId.HasValue && !accessibleClubIds.Contains(clubId.Value))
        {
            throw new ForbiddenException("You do not have access to this club's campaigns.", "CLUB_PERMISSION_DENIED");
        }

        var query = dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .Include(c => c.Club)
            .Include(c => c.Rounds)
            .Include(c => c.Questions)
                .ThenInclude(q => q.Options)
            .Where(c => accessibleClubIds.Contains(c.ClubId));

        if (clubId.HasValue)
        {
            query = query.Where(c => c.ClubId == clubId.Value);
        }

        var campaigns = await query
            .OrderByDescending(c => c.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return campaigns.Select(c => MapManagedResponse(c, c.Club?.Name ?? string.Empty)).ToList();
    }

    public async Task<ManagedCampaignResponse> GetManagedCampaignDetailAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .Include(c => c.Club)
            .Include(c => c.Rounds)
            .Include(c => c.Questions)
                .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            campaign.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER, ClubRole.INTERVIEWER],
            cancellationToken);

        return MapManagedResponse(campaign, campaign.Club?.Name ?? string.Empty);
    }

    public async Task<IReadOnlyList<PublicCampaignSummaryResponse>> GetPublicCampaignsAsync(
        Guid? clubId = null,
        CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;

        var query = dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .Where(c => c.Status == CampaignStatus.PUBLISHED && c.Club != null && c.Club.IsActive);

        if (clubId.HasValue)
        {
            query = query.Where(c => c.ClubId == clubId.Value);
        }

        return await query
            .OrderByDescending(c => c.OpenAtUtc)
            .Select(c => new PublicCampaignSummaryResponse(
                c.Id,
                c.ClubId,
                c.Club!.Slug,
                c.Club.Name,
                c.Title,
                c.Description,
                c.OpenAtUtc,
                c.CloseAtUtc,
                utcNow >= c.OpenAtUtc && utcNow <= c.CloseAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<PublicCampaignDetailResponse> GetPublicCampaignDetailAsync(
        Guid campaignId,
        CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;

        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .Include(c => c.Club)
            .Include(c => c.Rounds)
            .Include(c => c.Questions)
                .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(
                c => c.Id == campaignId
                    && c.Status == CampaignStatus.PUBLISHED
                    && c.Club != null
                    && c.Club.IsActive,
                cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        var clubName = campaign.Club!.Name;
        var rounds = campaign.Rounds
            .OrderBy(r => r.RoundOrder)
            .Select(r => new CampaignRoundResponse(r.Id, r.RoundType, r.RoundOrder, r.Title, r.Description))
            .ToList();

        var activeQuestions = campaign.Questions
            .Where(q => q.IsActive)
            .OrderBy(q => q.DisplayOrder)
            .Select(MapQuestionResponse)
            .ToList();

        return new PublicCampaignDetailResponse(
            campaign.Id,
            campaign.ClubId,
            campaign.Club.Slug,
            clubName,
            campaign.Title,
            campaign.Description,
            campaign.Requirements,
            campaign.OpenAtUtc,
            campaign.CloseAtUtc,
            utcNow >= campaign.OpenAtUtc && utcNow <= campaign.CloseAtUtc,
            campaign.TermsVersion,
            BuildConfirmationText(clubName),
            rounds,
            activeQuestions);
    }

    public async Task<CampaignQuestionResponse> CreateCampaignQuestionAsync(
        Guid campaignId,
        UpsertCampaignQuestionRequest request,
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

        if (campaign.Status is CampaignStatus.CLOSED or CampaignStatus.CANCELLED)
        {
            throw new ConflictException("Cannot add questions to a closed or cancelled campaign.", "CAMPAIGN_NOT_EDITABLE");
        }

        ValidateQuestionInput(request, out var normalizedMaxLength, out var validatedOptions);

        var questionId = Guid.NewGuid();
        var question = new CampaignQuestion
        {
            Id = questionId,
            CampaignId = campaignId,
            Prompt = request.Prompt.Trim(),
            Description = request.Description?.Trim(),
            QuestionType = request.QuestionType,
            IsRequired = request.IsRequired,
            DisplayOrder = request.DisplayOrder,
            MaxLength = normalizedMaxLength,
            IsActive = true,
            Options = validatedOptions.Select(o => new CampaignQuestionOption
            {
                Id = Guid.NewGuid(),
                QuestionId = questionId,
                Value = o.Value,
                Label = o.Label,
                DisplayOrder = o.DisplayOrder,
                IsActive = true
            }).ToList()
        };

        dbContext.CampaignQuestions.Add(question);
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapQuestionResponse(question);
    }

    public async Task<CampaignQuestionResponse> UpdateCampaignQuestionAsync(
        Guid campaignId,
        Guid questionId,
        UpsertCampaignQuestionRequest request,
        CancellationToken cancellationToken = default)
    {
        var question = await dbContext.CampaignQuestions
            .Include(q => q.Campaign)
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == questionId && q.CampaignId == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign question not found.", "CAMPAIGN_QUESTION_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            question.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (question.Campaign.Status is CampaignStatus.CLOSED or CampaignStatus.CANCELLED)
        {
            throw new ConflictException("Cannot edit questions of a closed or cancelled campaign.", "CAMPAIGN_NOT_EDITABLE");
        }

        ValidateQuestionInput(request, out var normalizedMaxLength, out var validatedOptions);

        question.Prompt = request.Prompt.Trim();
        question.Description = request.Description?.Trim();
        question.QuestionType = request.QuestionType;
        question.IsRequired = request.IsRequired;
        question.DisplayOrder = request.DisplayOrder;
        question.MaxLength = normalizedMaxLength;

        dbContext.CampaignQuestionOptions.RemoveRange(question.Options);
        var newOptions = validatedOptions.Select(o => new CampaignQuestionOption
        {
            Id = Guid.NewGuid(),
            QuestionId = question.Id,
            Value = o.Value,
            Label = o.Label,
            DisplayOrder = o.DisplayOrder,
            IsActive = true
        }).ToList();
        dbContext.CampaignQuestionOptions.AddRange(newOptions);
        question.Options = newOptions;

        await dbContext.SaveChangesAsync(cancellationToken);

        return MapQuestionResponse(question);
    }

    public async Task DeactivateCampaignQuestionAsync(
        Guid campaignId,
        Guid questionId,
        CancellationToken cancellationToken = default)
    {
        var question = await dbContext.CampaignQuestions
            .Include(q => q.Campaign)
            .FirstOrDefaultAsync(q => q.Id == questionId && q.CampaignId == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign question not found.", "CAMPAIGN_QUESTION_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            question.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (question.IsActive)
        {
            question.IsActive = false;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<CampaignQuestionResponse>> GetManagedCampaignQuestionsAsync(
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

        var questions = await dbContext.CampaignQuestions
            .AsNoTracking()
            .Include(q => q.Options)
            .Where(q => q.CampaignId == campaignId && q.IsActive)
            .OrderBy(q => q.DisplayOrder)
            .ToListAsync(cancellationToken);

        return questions.Select(MapQuestionResponse).ToList();
    }

    private async Task<RecruitmentCampaign> LoadCampaignWithClubAndRoundsAsync(
        Guid campaignId,
        CancellationToken cancellationToken)
    {
        return await dbContext.RecruitmentCampaigns
            .Include(c => c.Club)
            .Include(c => c.Rounds)
            .Include(c => c.Questions)
                .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");
    }

    private static void ValidateCampaignFields(
        string title,
        DateTime openAt,
        DateTime closeAt,
        out DateTime openUtc,
        out DateTime closeUtc)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new BadRequestException("Campaign title is required.", "CAMPAIGN_TITLE_REQUIRED");
        }

        openUtc = TimeZoneHelper.EnsureUtc(openAt);
        closeUtc = TimeZoneHelper.EnsureUtc(closeAt);

        if (openUtc >= closeUtc)
        {
            throw new BadRequestException("OpenAtUtc must be earlier than CloseAtUtc.", "INVALID_CAMPAIGN_WINDOW");
        }
    }

    private static void ValidateQuestionInput(
        UpsertCampaignQuestionRequest request,
        out int? normalizedMaxLength,
        out List<(string Value, string Label, int DisplayOrder)> validatedOptions)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            throw new BadRequestException("Question prompt is required.", "QUESTION_PROMPT_REQUIRED");
        }

        if (!Enum.IsDefined(request.QuestionType))
        {
            throw new BadRequestException("Invalid campaign question type.", "INVALID_QUESTION_TYPE");
        }

        validatedOptions = [];

        if (request.QuestionType is CampaignQuestionType.SHORT_TEXT or CampaignQuestionType.LONG_TEXT)
        {
            if (request.Options is { Count: > 0 })
            {
                throw new BadRequestException(
                    "Text questions must not include choice options.",
                    "OPTIONS_NOT_ALLOWED_FOR_TEXT_QUESTION");
            }

            var defaultMax = request.QuestionType == CampaignQuestionType.SHORT_TEXT ? 250 : 2000;
            normalizedMaxLength = request.MaxLength ?? defaultMax;
            if (normalizedMaxLength <= 0 || normalizedMaxLength > 4000)
            {
                throw new BadRequestException(
                    "Question MaxLength must be between 1 and 4000 characters.",
                    "INVALID_QUESTION_MAX_LENGTH");
            }
        }
        else
        {
            normalizedMaxLength = null;
            if (request.Options is null || request.Options.Count < 2)
            {
                throw new BadRequestException(
                    "Choice questions require at least 2 options.",
                    "CHOICE_OPTIONS_REQUIRED");
            }

            var seenValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var opt in request.Options)
            {
                if (string.IsNullOrWhiteSpace(opt.Value) || string.IsNullOrWhiteSpace(opt.Label))
                {
                    throw new BadRequestException("Option Value and Label are required.", "INVALID_QUESTION_OPTION");
                }

                var trimmedVal = opt.Value.Trim();
                if (!seenValues.Add(trimmedVal))
                {
                    throw new BadRequestException("Duplicate option values are not allowed in the same question.", "DUPLICATE_QUESTION_OPTION");
                }

                validatedOptions.Add((trimmedVal, opt.Label.Trim(), opt.DisplayOrder));
            }
        }
    }

    private static CampaignQuestionResponse MapQuestionResponse(CampaignQuestion q) => new(
        q.Id,
        q.CampaignId,
        q.Prompt,
        q.Description,
        q.QuestionType,
        q.IsRequired,
        q.DisplayOrder,
        q.MaxLength,
        q.IsActive,
        q.Options
            .Where(o => o.IsActive)
            .OrderBy(o => o.DisplayOrder)
            .Select(o => new CampaignQuestionOptionResponse(o.Id, o.Value, o.Label, o.DisplayOrder))
            .ToList());

    private static ManagedCampaignResponse MapManagedResponse(RecruitmentCampaign c, string clubName) => new(
        c.Id,
        c.ClubId,
        clubName,
        c.Title,
        c.Description,
        c.Requirements,
        c.OpenAtUtc,
        c.CloseAtUtc,
        c.Status,
        c.TermsVersion,
        c.CreatedAtUtc,
        c.PublishedAtUtc,
        c.ClosedAtUtc,
        c.CancelledAtUtc,
        c.Rounds
            .OrderBy(r => r.RoundOrder)
            .Select(r => new CampaignRoundResponse(r.Id, r.RoundType, r.RoundOrder, r.Title, r.Description))
            .ToList(),
        c.Questions
            .Where(q => q.IsActive)
            .OrderBy(q => q.DisplayOrder)
            .Select(MapQuestionResponse)
            .ToList());
}
