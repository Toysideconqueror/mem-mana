using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.InterviewSlots;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class InterviewSlotService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IInterviewSlotService
{
    private const int MaxLocationLength = 300; // Matches HasMaxLength(300) in AppDbContext.
    private const int MaxCapacity = 500;

    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<IReadOnlyList<InterviewSlotDto>> ListByCampaignAsync(Guid campaignId, int? roundNumber = null, CancellationToken cancellationToken = default)
    {
        if (roundNumber is not null and not (1 or 2))
        {
            throw new BadRequestException("roundNumber must be 1 or 2.");
        }

        var clubId = await GetCampaignClubIdAsync(campaignId, cancellationToken);

        switch (_currentUser.Role)
        {
            case UserRole.Admin:
                break;
            case UserRole.ClubManager:
            case UserRole.Interviewer:
                EnsureSameClub(clubId);
                break;
            case UserRole.Applicant:
                var applicantId = _currentUser.UserId;
                var hasApplication = await _dbContext.Applications
                    .AnyAsync(a => a.CampaignId == campaignId && a.ApplicantId == applicantId, cancellationToken);
                if (!hasApplication)
                {
                    throw new ForbiddenException("You can only view interview slots of campaigns you applied to.");
                }

                break;
            default:
                throw new ForbiddenException("You are not allowed to view interview slots.");
        }

        var query = _dbContext.InterviewSlots.AsNoTracking().Where(s => s.CampaignId == campaignId);
        if (roundNumber is not null)
        {
            query = query.Where(s => s.RoundNumber == roundNumber);
        }

        var slots = await ProjectToDto(query).ToListAsync(cancellationToken);

        return slots
            .OrderBy(s => s.RoundNumber)
            .ThenBy(s => s.StartTimeUtc)
            .ToList();
    }

    public async Task<InterviewSlotDto> CreateAsync(Guid campaignId, CreateInterviewSlotRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var clubId = await GetCampaignClubIdAsync(campaignId, cancellationToken);
        EnsureManagerOrAdminForClub(clubId);

        if (request.RoundNumber is not (1 or 2))
        {
            throw new BadRequestException("RoundNumber must be 1 or 2.");
        }

        var startUtc = ToUtc(request.StartTimeUtc);
        var endUtc = ToUtc(request.EndTimeUtc);
        if (endUtc <= startUtc)
        {
            throw new BadRequestException("EndTimeUtc must be after StartTimeUtc.");
        }

        if (request.Capacity is < 1 or > MaxCapacity)
        {
            throw new BadRequestException($"Capacity must be between 1 and {MaxCapacity}.");
        }

        var location = request.Location?.Trim() ?? string.Empty;
        if (location.Length == 0 || location.Length > MaxLocationLength)
        {
            throw new BadRequestException($"Location is required and must be at most {MaxLocationLength} characters.");
        }

        var slot = new InterviewSlot
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            RoundNumber = request.RoundNumber,
            StartTimeUtc = startUtc,
            EndTimeUtc = endUtc,
            Location = location,
            Capacity = request.Capacity,
            BookedCount = 0
        };
        _dbContext.InterviewSlots.Add(slot);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await ProjectToDto(_dbContext.InterviewSlots.AsNoTracking().Where(s => s.Id == slot.Id))
            .SingleAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid slotId, CancellationToken cancellationToken = default)
    {
        var slot = await _dbContext.InterviewSlots
            .Include(s => s.Campaign)
            .SingleOrDefaultAsync(s => s.Id == slotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.");

        EnsureManagerOrAdminForClub(slot.Campaign.ClubId);

        var hasActiveBookings = await _dbContext.Bookings
            .AnyAsync(b => b.InterviewSlotId == slotId && b.Status == BookingStatus.Active, cancellationToken);
        if (slot.BookedCount > 0 || hasActiveBookings)
        {
            throw new ConflictException("Cannot delete an interview slot that already has bookings.");
        }

        // Deleting the slot cascades to its evaluations, so a slot that was already scored is kept.
        var hasEvaluations = await _dbContext.Evaluations
            .AnyAsync(e => e.InterviewSlotId == slotId, cancellationToken);
        if (hasEvaluations)
        {
            throw new ConflictException("Cannot delete an interview slot that already has evaluations.");
        }

        _dbContext.InterviewSlots.Remove(slot);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    internal static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private async Task<Guid> GetCampaignClubIdAsync(Guid campaignId, CancellationToken cancellationToken) =>
        await _dbContext.Campaigns
            .AsNoTracking()
            .Where(c => c.Id == campaignId)
            .Select(c => (Guid?)c.ClubId)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Campaign not found.");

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
                throw new ForbiddenException("Only club managers and admins can manage interview slots.");
        }
    }

    private static IQueryable<InterviewSlotDto> ProjectToDto(IQueryable<InterviewSlot> query) =>
        query.Select(s => new InterviewSlotDto(
            s.Id,
            s.CampaignId,
            s.RoundNumber,
            s.StartTimeUtc,
            s.EndTimeUtc,
            s.Location,
            s.Capacity,
            s.BookedCount,
            s.Capacity - s.BookedCount,
            s.InterviewerAssignments
                .OrderBy(a => a.Interviewer.FullName)
                .Select(a => new InterviewerBriefDto(a.InterviewerId, a.Interviewer.FullName, a.Interviewer.Email))
                .ToList()));
}
