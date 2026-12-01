using System.Net.Mail;
using System.Text.Json;
using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Application.Services;

public sealed class ApplicationService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext,
    IApplicantEmailService? emailService = null) : IApplicationService
{
    public async Task<SubmitApplicationResponse> SubmitApplicationAsync(
        SubmitApplicationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!request.AcceptedTerms)
        {
            throw new BadRequestException(
                "You must accept the club recruitment terms before submitting.",
                "TERMS_NOT_ACCEPTED");
        }

        ValidateRequiredFields(request);

        var utcNow = DateTime.UtcNow;

        var campaign = await dbContext.RecruitmentCampaigns
            .AsNoTracking()
            .Include(c => c.Club)
            .FirstOrDefaultAsync(c => c.Id == request.CampaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.", "CAMPAIGN_NOT_FOUND");

        if (campaign.Club is null || !campaign.Club.IsActive
            || campaign.Status != CampaignStatus.PUBLISHED
            || utcNow < campaign.OpenAtUtc
            || utcNow > campaign.CloseAtUtc)
        {
            throw new BadRequestException(
                "This recruitment campaign is not currently accepting applications.",
                "CAMPAIGN_NOT_ACCEPTING_APPLICATIONS");
        }

        var normalizedStudentCode = request.StudentCode.Trim().ToUpperInvariant();
        var duplicateExists = await dbContext.Applications
            .AsNoTracking()
            .AnyAsync(
                a => a.CampaignId == campaign.Id && a.NormalizedStudentCode == normalizedStudentCode,
                cancellationToken);

        if (duplicateExists)
        {
            throw new ConflictException(
                "An application with this student code already exists in this campaign.",
                "DUPLICATE_STUDENT_CODE");
        }

        var activeQuestions = await dbContext.CampaignQuestions
            .AsNoTracking()
            .Include(q => q.Options)
            .Where(q => q.CampaignId == campaign.Id && q.IsActive)
            .OrderBy(q => q.DisplayOrder)
            .ToListAsync(cancellationToken);

        var applicationId = Guid.NewGuid();
        var answerEntities = ValidateAndBuildAnswerSnapshots(applicationId, activeQuestions, request.Answers);

        var trimmedEmail = request.Email.Trim();
        var confirmationText = CampaignService.BuildConfirmationText(campaign.Club.Name);

        var application = new ApplicantEntity
        {
            Id = applicationId,
            CampaignId = campaign.Id,
            FullName = request.FullName.Trim(),
            StudentCode = request.StudentCode.Trim(),
            NormalizedStudentCode = normalizedStudentCode,
            Major = request.Major.Trim(),
            Semester = request.Semester.Trim(),
            Email = trimmedEmail.ToLowerInvariant(),
            NormalizedEmail = StaffPermissionGuard.NormalizeEmail(trimmedEmail),
            PhoneNumber = request.PhoneNumber.Trim(),
            FacebookUrl = request.FacebookUrl.Trim(),
            AcceptedTermsText = confirmationText,
            TermsVersion = campaign.TermsVersion,
            AcceptedTermsAtUtc = utcNow,
            SubmittedAtUtc = utcNow,
            Answers = answerEntities
        };

        var rawToken = ApplicationTokenHelper.GenerateRawToken();
        var tokenHash = ApplicationTokenHelper.ComputeSha256Hex(rawToken);
        var tokenExpiry = campaign.CloseAtUtc.AddDays(60) > utcNow.AddDays(60)
            ? campaign.CloseAtUtc.AddDays(60)
            : utcNow.AddDays(60);

        var accessToken = new ApplicationAccessToken
        {
            Id = Guid.NewGuid(),
            ApplicationId = application.Id,
            TokenHash = tokenHash,
            ExpiresAtUtc = tokenExpiry
        };

        dbContext.Applications.Add(application);
        dbContext.ApplicationAccessTokens.Add(accessToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException(
                "An application with this student code already exists in this campaign.",
                "DUPLICATE_STUDENT_CODE");
        }

        var emailSent = false;
        if (emailService is not null)
        {
            try
            {
                var outcome = await emailService.SendApplicationSubmittedAsync(
                    campaign.ClubId,
                    application.Id,
                    application.Email,
                    application.FullName,
                    campaign.Club.Name,
                    campaign.Title,
                    rawToken,
                    cancellationToken);
                emailSent = outcome.Succeeded;
            }
            catch
            {
                emailSent = false;
            }
        }

        return new SubmitApplicationResponse(
            application.Id,
            campaign.Id,
            campaign.Club.Name,
            campaign.Title,
            application.SubmittedAtUtc,
            emailSent,
            "Application submitted successfully. Please check your email for the status tracking link.");
    }

    public async Task<LookupApplicationStatusResponse> LookupApplicationByTokenAsync(
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await ApplicationTokenHelper.VerifyAndResolveTokenAsync(dbContext, rawToken, cancellationToken);
        accessToken.LastUsedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        var app = accessToken.Application!;
        var campaign = app.Campaign!;
        var clubName = campaign.Club?.Name ?? string.Empty;

        var publishedResults = await dbContext.RoundResults
            .AsNoTracking()
            .Include(rr => rr.CampaignRound)
            .Where(rr => rr.ApplicationId == app.Id && rr.IsPublished && rr.CampaignRound != null)
            .ToListAsync(cancellationToken);

        var screeningPub = publishedResults.FirstOrDefault(r => r.CampaignRound!.RoundType == CampaignRoundType.SCREENING);
        var finalPub = publishedResults.FirstOrDefault(r => r.CampaignRound!.RoundType == CampaignRoundType.INTERVIEW);

        var invitation = await dbContext.InterviewInvitations
            .AsNoTracking()
            .FirstOrDefaultAsync(
                i => i.ApplicationId == app.Id && i.Status == InvitationStatus.ACTIVE,
                cancellationToken);

        var activeBooking = await dbContext.InterviewBookings
            .AsNoTracking()
            .Include(b => b.Slot)
            .FirstOrDefaultAsync(
                b => b.ApplicationId == app.Id && b.Status == BookingStatus.ACTIVE && b.Slot != null,
                cancellationToken);

        var utcNow = DateTime.UtcNow;
        var canBook = screeningPub?.Decision == RoundDecision.PASS
            && finalPub is null
            && activeBooking is null
            && invitation is not null
            && invitation.BookingDeadlineUtc > utcNow;

        var currentStage = "SUBMITTED";
        if (finalPub is not null && finalPub.Decision is RoundDecision.PASS or RoundDecision.FAIL)
        {
            currentStage = finalPub.Decision == RoundDecision.PASS ? "FINAL_PASSED" : "FINAL_FAILED";
        }
        else if (activeBooking is not null)
        {
            currentStage = "INTERVIEW_BOOKED";
        }
        else if (screeningPub is not null && screeningPub.Decision is RoundDecision.PASS or RoundDecision.FAIL)
        {
            if (screeningPub.Decision == RoundDecision.PASS && invitation is not null)
            {
                currentStage = "INTERVIEW_INVITED";
            }
            else
            {
                currentStage = screeningPub.Decision == RoundDecision.PASS ? "ROUND1_PASSED" : "ROUND1_FAILED";
            }
        }

        var bookingSummary = activeBooking is null
            ? null
            : new ApplicantBookingSummary(
                activeBooking.Id,
                activeBooking.SlotId,
                activeBooking.Slot!.StartAtUtc,
                activeBooking.Slot.EndAtUtc,
                activeBooking.Slot.Mode.ToString(),
                activeBooking.Slot.LocationOrLink);

        return new LookupApplicationStatusResponse(
            clubName,
            campaign.Title,
            app.FullName,
            app.SubmittedAtUtc,
            CurrentStage: currentStage,
            ScreeningDecision: screeningPub?.Decision.ToString(),
            FinalDecision: finalPub?.Decision.ToString(),
            CanBookInterview: canBook,
            BookingDeadlineUtc: invitation?.BookingDeadlineUtc,
            ActiveBooking: bookingSummary);
    }

    public async Task<IReadOnlyList<ManagedApplicationResponse>> GetCampaignApplicationsAsync(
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

        var apps = await dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Answers)
            .Where(a => a.CampaignId == campaignId)
            .OrderByDescending(a => a.SubmittedAtUtc)
            .ToListAsync(cancellationToken);

        return apps.Select(MapManagedApplication).ToList();
    }

    public async Task<ManagedApplicationResponse> GetManagedApplicationByIdAsync(
        Guid applicationId,
        CancellationToken cancellationToken = default)
    {
        var application = await dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Campaign)
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application not found.", "APPLICATION_NOT_FOUND");

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            application.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER, ClubRole.INTERVIEWER],
            cancellationToken);

        if (!actor.IsSystemAdmin)
        {
            var roles = await StaffPermissionGuard.GetActiveClubRolesAsync(
                dbContext,
                actor,
                application.Campaign.ClubId,
                cancellationToken);

            var isManagerOrRecruiter = roles.Contains(ClubRole.CLUB_MANAGER) || roles.Contains(ClubRole.RECRUITER);
            if (!isManagerOrRecruiter)
            {
                var activeBookedSlotId = await dbContext.InterviewBookings
                    .AsNoTracking()
                    .Where(b => b.ApplicationId == application.Id && b.Status == BookingStatus.ACTIVE)
                    .Select(b => (Guid?)b.SlotId)
                    .FirstOrDefaultAsync(cancellationToken);

                var isAssigned = await dbContext.InterviewAssignments
                    .AsNoTracking()
                    .AnyAsync(
                        ia => ia.InterviewerUserId == actor.Id
                            && ia.IsActive
                            && (ia.ApplicationId == application.Id
                                || (activeBookedSlotId.HasValue && ia.SlotId == activeBookedSlotId.Value && ia.ApplicationId == null)),
                        cancellationToken);

                if (!isAssigned)
                {
                    throw new ForbiddenException(
                        "Interviewer can only access applications assigned to them.",
                        "APPLICATION_NOT_ASSIGNED");
                }
            }
        }

        return MapManagedApplication(application);
    }

    private static List<ApplicationAnswer> ValidateAndBuildAnswerSnapshots(
        Guid applicationId,
        List<CampaignQuestion> activeQuestions,
        IReadOnlyList<SubmitApplicationAnswerRequest>? submittedAnswers)
    {
        var provided = submittedAnswers ?? [];
        var providedByQuestionId = new Dictionary<Guid, SubmitApplicationAnswerRequest>();

        foreach (var item in provided)
        {
            if (!providedByQuestionId.TryAdd(item.QuestionId, item))
            {
                throw new BadRequestException("Duplicate answer submitted for the same question.", "DUPLICATE_QUESTION_ANSWER");
            }
        }

        var activeQuestionIds = activeQuestions.Select(q => q.Id).ToHashSet();
        foreach (var qId in providedByQuestionId.Keys)
        {
            if (!activeQuestionIds.Contains(qId))
            {
                throw new BadRequestException(
                    "Submitted answer references a question that does not belong to this campaign or is inactive.",
                    "INVALID_QUESTION_FOR_CAMPAIGN");
            }
        }

        var answerEntities = new List<ApplicationAnswer>(activeQuestions.Count);

        foreach (var question in activeQuestions)
        {
            providedByQuestionId.TryGetValue(question.Id, out var answerInput);

            if (question.QuestionType is CampaignQuestionType.SHORT_TEXT or CampaignQuestionType.LONG_TEXT)
            {
                if (answerInput?.SelectedOptionValues is { Count: > 0 })
                {
                    throw new BadRequestException(
                        $"Question '{question.Prompt}' expects text, not option selections.",
                        "ANSWER_TYPE_MISMATCH");
                }

                var trimmedText = string.IsNullOrWhiteSpace(answerInput?.TextAnswer)
                    ? null
                    : answerInput!.TextAnswer!.Trim();

                if (question.IsRequired && string.IsNullOrEmpty(trimmedText))
                {
                    throw new BadRequestException(
                        $"Question '{question.Prompt}' is required.",
                        "REQUIRED_QUESTION_UNANSWERED");
                }

                if (trimmedText is not null && question.MaxLength.HasValue && trimmedText.Length > question.MaxLength.Value)
                {
                    throw new BadRequestException(
                        $"Answer for '{question.Prompt}' exceeds maximum length of {question.MaxLength.Value} characters.",
                        "ANSWER_TOO_LONG");
                }

                if (trimmedText is not null || question.IsRequired)
                {
                    answerEntities.Add(new ApplicationAnswer
                    {
                        Id = Guid.NewGuid(),
                        ApplicationId = applicationId,
                        QuestionId = question.Id,
                        QuestionPromptSnapshot = question.Prompt,
                        QuestionTypeSnapshot = question.QuestionType,
                        IsRequiredSnapshot = question.IsRequired,
                        DisplayOrderSnapshot = question.DisplayOrder,
                        AvailableOptionsSnapshotJson = null,
                        AnswerText = trimmedText,
                        SelectedOptionsSnapshotJson = null
                    });
                }
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(answerInput?.TextAnswer))
                {
                    throw new BadRequestException(
                        $"Choice question '{question.Prompt}' does not accept free-text answers.",
                        "ANSWER_TYPE_MISMATCH");
                }

                var selectedValues = answerInput?.SelectedOptionValues?
                    .Where(v => !string.IsNullOrWhiteSpace(v))
                    .Select(v => v.Trim())
                    .ToList() ?? [];

                if (selectedValues.Distinct(StringComparer.OrdinalIgnoreCase).Count() != selectedValues.Count)
                {
                    throw new BadRequestException(
                        $"Duplicate options selected for question '{question.Prompt}'.",
                        "DUPLICATE_SELECTED_OPTION");
                }

                if (question.IsRequired && selectedValues.Count == 0)
                {
                    throw new BadRequestException(
                        $"Question '{question.Prompt}' is required.",
                        "REQUIRED_QUESTION_UNANSWERED");
                }

                if (question.QuestionType == CampaignQuestionType.SINGLE_CHOICE && selectedValues.Count > 1)
                {
                    throw new BadRequestException(
                        $"Single-choice question '{question.Prompt}' allows only one selected option.",
                        "ANSWER_TYPE_MISMATCH");
                }

                var activeOptions = question.Options
                    .Where(o => o.IsActive)
                    .OrderBy(o => o.DisplayOrder)
                    .Select(o => new ApplicationAnswerOptionSnapshot(o.Value, o.Label))
                    .ToList();

                var optionByValue = activeOptions.ToDictionary(o => o.Value, StringComparer.OrdinalIgnoreCase);
                var selectedSnapshots = new List<ApplicationAnswerOptionSnapshot>(selectedValues.Count);

                foreach (var val in selectedValues)
                {
                    if (!optionByValue.TryGetValue(val, out var matchedOpt))
                    {
                        throw new BadRequestException(
                            $"Option '{val}' is not valid for question '{question.Prompt}'.",
                            "INVALID_CHOICE_OPTION");
                    }
                    selectedSnapshots.Add(matchedOpt);
                }

                if (selectedSnapshots.Count > 0 || question.IsRequired)
                {
                    answerEntities.Add(new ApplicationAnswer
                    {
                        Id = Guid.NewGuid(),
                        ApplicationId = applicationId,
                        QuestionId = question.Id,
                        QuestionPromptSnapshot = question.Prompt,
                        QuestionTypeSnapshot = question.QuestionType,
                        IsRequiredSnapshot = question.IsRequired,
                        DisplayOrderSnapshot = question.DisplayOrder,
                        AvailableOptionsSnapshotJson = JsonSerializer.Serialize(activeOptions),
                        AnswerText = null,
                        SelectedOptionsSnapshotJson = JsonSerializer.Serialize(selectedSnapshots)
                    });
                }
            }
        }

        return answerEntities;
    }

    private static ManagedApplicationResponse MapManagedApplication(ApplicantEntity a)
    {
        var answers = a.Answers
            .OrderBy(ans => ans.DisplayOrderSnapshot)
            .Select(ans =>
            {
                var selected = string.IsNullOrWhiteSpace(ans.SelectedOptionsSnapshotJson)
                    ? []
                    : JsonSerializer.Deserialize<List<ApplicationAnswerOptionSnapshot>>(ans.SelectedOptionsSnapshotJson) ?? [];

                var available = string.IsNullOrWhiteSpace(ans.AvailableOptionsSnapshotJson)
                    ? []
                    : JsonSerializer.Deserialize<List<ApplicationAnswerOptionSnapshot>>(ans.AvailableOptionsSnapshotJson) ?? [];

                return new ApplicationAnswerResponse(
                    ans.QuestionId,
                    ans.QuestionPromptSnapshot,
                    ans.QuestionTypeSnapshot,
                    ans.IsRequiredSnapshot,
                    ans.DisplayOrderSnapshot,
                    ans.AnswerText,
                    selected,
                    available);
            })
            .ToList();

        return new ManagedApplicationResponse(
            a.Id,
            a.CampaignId,
            a.FullName,
            a.StudentCode,
            a.Major,
            a.Semester,
            a.Email,
            a.PhoneNumber,
            a.FacebookUrl,
            a.AcceptedTermsText,
            a.TermsVersion,
            a.AcceptedTermsAtUtc,
            a.SubmittedAtUtc,
            answers);
    }

    private static void ValidateRequiredFields(SubmitApplicationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName)
            || string.IsNullOrWhiteSpace(request.StudentCode)
            || string.IsNullOrWhiteSpace(request.Major)
            || string.IsNullOrWhiteSpace(request.Semester)
            || string.IsNullOrWhiteSpace(request.Email)
            || string.IsNullOrWhiteSpace(request.PhoneNumber)
            || string.IsNullOrWhiteSpace(request.FacebookUrl))
        {
            throw new BadRequestException("All required application fields must be provided.", "MISSING_REQUIRED_FIELDS");
        }

        if (!MailAddress.TryCreate(request.Email.Trim(), out _))
        {
            throw new BadRequestException("Invalid email address.", "INVALID_EMAIL");
        }

        if (!Uri.TryCreate(request.FacebookUrl.Trim(), UriKind.Absolute, out var fbUri)
            || (fbUri.Scheme != Uri.UriSchemeHttp && fbUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new BadRequestException("FacebookUrl must be a valid HTTP/HTTPS URL.", "INVALID_FACEBOOK_URL");
        }
    }
}
