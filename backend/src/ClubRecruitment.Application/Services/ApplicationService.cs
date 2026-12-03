using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Application.Services;

public sealed class ApplicationService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IApplicationService
{
    private const int MaxMotivationLength = 4000; // Matches HasMaxLength(4000) in AppDbContext.
    private const int MaxPortfolioUrlLength = 1000; // Matches HasMaxLength(1000) in AppDbContext.

    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<ApplicationDto> CreateAsync(CreateApplicationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_currentUser.Role != UserRole.Applicant)
        {
            throw new ForbiddenException("Only applicants can apply to a campaign.");
        }

        var motivation = request.Motivation?.Trim() ?? string.Empty;
        if (motivation.Length == 0)
        {
            throw new BadRequestException("Motivation is required.");
        }

        if (motivation.Length > MaxMotivationLength)
        {
            throw new BadRequestException($"Motivation must be at most {MaxMotivationLength} characters.");
        }

        var portfolioUrl = string.IsNullOrWhiteSpace(request.PortfolioUrl) ? null : request.PortfolioUrl.Trim();
        if (portfolioUrl is not null
            && (portfolioUrl.Length > MaxPortfolioUrlLength
                || !Uri.TryCreate(portfolioUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
        {
            throw new BadRequestException("PortfolioUrl must be an absolute http(s) URL of at most 1000 characters.");
        }

        var campaign = await _dbContext.Campaigns
            .AsNoTracking()
            .Where(c => c.Id == request.CampaignId)
            .Select(c => new { c.Id, c.Status, c.ApplicationDeadlineUtc })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Campaign not found.");

        if (campaign.Status != CampaignStatus.Open)
        {
            throw new ConflictException("This campaign is not open for applications.");
        }

        if (DateTime.UtcNow > campaign.ApplicationDeadlineUtc)
        {
            throw new ConflictException("The application deadline for this campaign has passed.");
        }

        var applicantId = _currentUser.UserId;
        var alreadyApplied = await _dbContext.Applications
            .AnyAsync(a => a.CampaignId == campaign.Id && a.ApplicantId == applicantId, cancellationToken);
        if (alreadyApplied)
        {
            throw new ConflictException("You have already applied to this campaign.");
        }

        var application = new ApplicationEntity
        {
            Id = Guid.NewGuid(),
            CampaignId = campaign.Id,
            ApplicantId = applicantId,
            Motivation = motivation,
            PortfolioUrl = portfolioUrl,
            Status = ApplicationStatus.Submitted
        };
        _dbContext.Applications.Add(application);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique (CampaignId, ApplicantId) index caught a concurrent duplicate submit.
            throw new ConflictException("You have already applied to this campaign.");
        }

        return await GetDtoAsync(application.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<ApplicationDto>> ListMineAsync(CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.Applicant)
        {
            throw new ForbiddenException("Only applicants have their own applications.");
        }

        var applicantId = _currentUser.UserId;
        var rows = await ProjectToDto(_dbContext.Applications.Where(a => a.ApplicantId == applicantId))
            .ToListAsync(cancellationToken);

        return rows.OrderByDescending(a => a.CreatedAtUtc).ToList();
    }

    public async Task<ApplicationDto> GetByIdAsync(Guid applicationId, CancellationToken cancellationToken = default)
    {
        var dto = await ProjectToDto(_dbContext.Applications.Where(a => a.Id == applicationId))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Application not found.");

        switch (_currentUser.Role)
        {
            case UserRole.Admin:
                break;
            case UserRole.ClubManager:
                EnsureSameClub(dto.ClubId);
                break;
            case UserRole.Applicant when dto.ApplicantId == _currentUser.UserId:
                break;
            case UserRole.Interviewer:
                await EnsureInterviewerOfApplicationAsync(applicationId, cancellationToken);
                break;
            default:
                throw new ForbiddenException("You are not allowed to view this application.");
        }

        // ApplicationDto carries no evaluation data, so InternalNotes can never leak through this endpoint.
        return dto;
    }

    public async Task<IReadOnlyList<ApplicationDto>> ListByCampaignAsync(Guid campaignId, CancellationToken cancellationToken = default)
    {
        var clubId = await _dbContext.Campaigns
            .AsNoTracking()
            .Where(c => c.Id == campaignId)
            .Select(c => (Guid?)c.ClubId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Campaign not found.");

        EnsureManagerOrAdminForClub(clubId);

        var rows = await ProjectToDto(_dbContext.Applications.Where(a => a.CampaignId == campaignId))
            .ToListAsync(cancellationToken);

        return rows.OrderBy(a => a.CreatedAtUtc).ToList();
    }

    public async Task<ApplicationDto> SetRound1EligibilityAsync(Guid applicationId, Round1EligibilityRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var application = await _dbContext.Applications
            .Include(a => a.Campaign)
            .SingleOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException("Application not found.");

        EnsureManagerOrAdminForClub(application.Campaign.ClubId);

        if (application.Status != ApplicationStatus.Submitted)
        {
            throw new ConflictException(
                $"Round 1 eligibility can only be decided for applications in status {ApplicationStatus.Submitted} (current: {application.Status}).");
        }

        application.Status = request.Approve ? ApplicationStatus.ApprovedForRound1 : ApplicationStatus.Rejected;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await GetDtoAsync(application.Id, cancellationToken);
    }

    private async Task EnsureInterviewerOfApplicationAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var interviewerId = _currentUser.UserId;
        var isAssigned = await _dbContext.Bookings
            .Where(b => b.ApplicationId == applicationId && b.Status == BookingStatus.Active)
            .AnyAsync(b => _dbContext.InterviewerAssignments
                .Any(a => a.InterviewSlotId == b.InterviewSlotId && a.InterviewerId == interviewerId), cancellationToken);

        if (!isAssigned)
        {
            throw new ForbiddenException("You are not assigned to an interview slot for this application.");
        }
    }

    private void EnsureSameClub(Guid clubId)
    {
        if (_currentUser.ClubId != clubId)
        {
            throw new ForbiddenException("You can only access data of your own club.");
        }
    }

    private void EnsureManagerOrAdminForClub(Guid clubId)
    {
        switch (_currentUser.Role)
        {
            case UserRole.Admin:
                return;
            case UserRole.ClubManager:
                EnsureSameClub(clubId);
                return;
            default:
                throw new ForbiddenException("Only club managers and admins can manage applications.");
        }
    }

    private async Task<ApplicationDto> GetDtoAsync(Guid applicationId, CancellationToken cancellationToken) =>
        await ProjectToDto(_dbContext.Applications.Where(a => a.Id == applicationId))
            .SingleAsync(cancellationToken);

    private static IQueryable<ApplicationDto> ProjectToDto(IQueryable<ApplicationEntity> query) =>
        query
            .AsNoTracking()
            .Select(a => new ApplicationDto(
                a.Id,
                a.CampaignId,
                a.Campaign.Title,
                a.Campaign.ClubId,
                a.Campaign.Club.Name,
                a.ApplicantId,
                a.Applicant.FullName,
                a.Applicant.Email,
                a.Applicant.StudentCode,
                a.Motivation,
                a.PortfolioUrl,
                a.Status,
                a.CreatedAtUtc));
}
