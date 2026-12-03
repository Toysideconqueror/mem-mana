using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Campaigns;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class CampaignService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : ICampaignService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<IReadOnlyList<CampaignDto>> ListAsync(
        Guid? clubId = null, CampaignStatus? status = null, CancellationToken cancellationToken = default)
    {
        var query = VisibleTo(_dbContext.Campaigns.AsNoTracking());
        if (clubId is { } club)
        {
            query = query.Where(c => c.ClubId == club);
        }

        if (status is { } wanted)
        {
            query = query.Where(c => c.Status == wanted);
        }

        return await Project(query.OrderByDescending(c => c.CreatedAtUtc)).ToListAsync(cancellationToken);
    }

    public async Task<CampaignDto> GetByIdAsync(
        Guid campaignId, CancellationToken cancellationToken = default) =>
        await Project(VisibleTo(_dbContext.Campaigns.AsNoTracking()).Where(c => c.Id == campaignId))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Campaign not found.");

    public async Task<CampaignDto> CreateAsync(
        CreateCampaignRequest request, CancellationToken cancellationToken = default)
    {
        var clubId = ResolveClubIdForCreate(request.ClubId);
        var club = await _dbContext.Clubs.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == clubId, cancellationToken)
            ?? throw new NotFoundException("Club not found.");
        if (!club.IsActive)
        {
            throw new BadRequestException("Cannot create a campaign for an inactive club.");
        }

        var deadline = ToUtc(request.ApplicationDeadlineUtc);
        EnsureFutureDeadline(deadline);
        var campaign = new Campaign
        {
            Id = Guid.NewGuid(),
            ClubId = clubId,
            Title = Required(request.Title, "Title", 250),
            Description = Description(request.Description),
            Round1Title = Required(request.Round1Title, "Round1Title", 200),
            Round2Title = Required(request.Round2Title, "Round2Title", 200),
            ApplicationDeadlineUtc = deadline,
            Status = CampaignStatus.Draft
        };
        _dbContext.Campaigns.Add(campaign);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return await LoadDtoAsync(campaign.Id, cancellationToken);
    }

    public async Task<CampaignDto> UpdateAsync(
        Guid campaignId, UpdateCampaignRequest request, CancellationToken cancellationToken = default)
    {
        var campaign = await LoadManageableAsync(campaignId, cancellationToken);
        var deadline = ToUtc(request.ApplicationDeadlineUtc);
        if (Math.Abs((deadline - campaign.ApplicationDeadlineUtc).TotalMinutes) >= 1)
        {
            // Only a changed deadline must be in the future, so past campaigns stay editable.
            // Minute granularity: the FE edits deadlines via datetime-local, which drops seconds.
            EnsureFutureDeadline(deadline);
        }

        campaign.Title = Required(request.Title, "Title", 250);
        campaign.Description = Description(request.Description);
        campaign.Round1Title = Required(request.Round1Title, "Round1Title", 200);
        campaign.Round2Title = Required(request.Round2Title, "Round2Title", 200);
        campaign.ApplicationDeadlineUtc = deadline;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return await LoadDtoAsync(campaign.Id, cancellationToken);
    }

    public async Task<CampaignDto> UpdateStatusAsync(
        Guid campaignId, UpdateCampaignStatusRequest request, CancellationToken cancellationToken = default)
    {
        var campaign = await LoadManageableAsync(campaignId, cancellationToken);
        if (campaign.Status != request.Status)
        {
            if (!IsAllowedTransition(campaign.Status, request.Status))
            {
                throw new BadRequestException(
                    $"Cannot change campaign status from {campaign.Status} to {request.Status}.");
            }

            if (request.Status == CampaignStatus.Open && campaign.ApplicationDeadlineUtc <= DateTime.UtcNow)
            {
                throw new BadRequestException(
                    "Cannot open a campaign whose application deadline has passed.");
            }

            campaign.Status = request.Status;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return await LoadDtoAsync(campaign.Id, cancellationToken);
    }

    private IQueryable<Campaign> VisibleTo(IQueryable<Campaign> query)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return query.Where(c => c.Status != CampaignStatus.Draft);
        }

        return _currentUser.Role switch
        {
            UserRole.Admin => query,
            UserRole.ClubManager when _currentUser.ClubId is { } own =>
                query.Where(c => c.Status != CampaignStatus.Draft || c.ClubId == own),
            _ => query.Where(c => c.Status != CampaignStatus.Draft)
        };
    }

    private Guid ResolveClubIdForCreate(Guid? requestedClubId)
    {
        if (!_currentUser.IsAuthenticated)
        {
            throw new UnauthorizedException("Authentication is required.");
        }

        return _currentUser.Role switch
        {
            UserRole.Admin => requestedClubId ?? throw new BadRequestException("ClubId is required."),
            UserRole.ClubManager => _currentUser.ClubId
                ?? throw new ForbiddenException("Club manager is not assigned to a club."),
            _ => throw new ForbiddenException("Only Admin or ClubManager can create campaigns.")
        };
    }

    private async Task<Campaign> LoadManageableAsync(Guid campaignId, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsAuthenticated)
        {
            throw new UnauthorizedException("Authentication is required.");
        }

        var campaign = await _dbContext.Campaigns
            .SingleOrDefaultAsync(c => c.Id == campaignId, cancellationToken)
            ?? throw new NotFoundException("Campaign not found.");
        var allowed = _currentUser.Role switch
        {
            UserRole.Admin => true,
            UserRole.ClubManager => _currentUser.ClubId == campaign.ClubId,
            _ => false
        };
        return allowed ? campaign : throw new ForbiddenException("You cannot manage this campaign.");
    }

    private async Task<CampaignDto> LoadDtoAsync(Guid campaignId, CancellationToken cancellationToken) =>
        await Project(_dbContext.Campaigns.AsNoTracking().Where(c => c.Id == campaignId))
            .SingleAsync(cancellationToken);

    private static IQueryable<CampaignDto> Project(IQueryable<Campaign> query) =>
        query.Select(c => new CampaignDto(
            c.Id, c.ClubId, c.Club.Name, c.Title, c.Description, c.Status, c.ApplicationDeadlineUtc,
            c.Round1Title, c.Round2Title, c.Applications.Count(), c.CreatedAtUtc));

    private static bool IsAllowedTransition(CampaignStatus from, CampaignStatus to) => (from, to) switch
    {
        (CampaignStatus.Draft, CampaignStatus.Open) => true,
        (CampaignStatus.Open, CampaignStatus.Closed) => true,
        (CampaignStatus.Closed, CampaignStatus.Open) => true,
        _ => false
    };

    private static void EnsureFutureDeadline(DateTime deadlineUtc)
    {
        if (deadlineUtc <= DateTime.UtcNow)
        {
            throw new BadRequestException("Application deadline must be in the future.");
        }
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static string Required(string? value, string field, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new BadRequestException($"{field} is required.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > max)
        {
            throw new BadRequestException($"{field} must be at most {max} characters.");
        }

        return trimmed;
    }

    private static string Description(string? value)
    {
        var description = value?.Trim() ?? string.Empty;
        return description.Length > 4000
            ? throw new BadRequestException("Description must be at most 4000 characters.")
            : description;
    }
}
