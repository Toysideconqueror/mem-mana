using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.InterviewerAssignments;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class InterviewerAssignmentService(
    IAppDbContext dbContext,
    ICurrentUserService currentUser) : IInterviewerAssignmentService
{
    private readonly IAppDbContext _dbContext = dbContext;
    private readonly ICurrentUserService _currentUser = currentUser;

    public async Task<AssignmentDto> AssignAsync(Guid slotId, AssignInterviewerRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var slot = await LoadManagedSlotAsync(slotId, cancellationToken);

        var interviewer = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == request.InterviewerId)
            .Select(u => new { u.Id, u.FullName, u.Email, u.Role, u.ClubId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Interviewer not found.");

        if (interviewer.Role != UserRole.Interviewer || interviewer.ClubId != slot.ClubId)
        {
            throw new BadRequestException("The user must be an Interviewer of the campaign's club.");
        }

        var alreadyAssigned = await _dbContext.InterviewerAssignments
            .AnyAsync(a => a.InterviewSlotId == slot.Id && a.InterviewerId == interviewer.Id, cancellationToken);
        if (alreadyAssigned)
        {
            throw new ConflictException("This interviewer is already assigned to the interview slot.");
        }

        // Half-open intervals: [10:00, 11:00) and [11:00, 12:00) are adjacent, not overlapping.
        var hasOverlap = await _dbContext.InterviewerAssignments
            .Where(a => a.InterviewerId == interviewer.Id)
            .AnyAsync(a => a.InterviewSlot.StartTimeUtc < slot.EndTimeUtc
                && slot.StartTimeUtc < a.InterviewSlot.EndTimeUtc, cancellationToken);
        if (hasOverlap)
        {
            throw new ConflictException("This interviewer is already assigned to another interview slot at an overlapping time.");
        }

        var assignment = new InterviewerAssignment
        {
            Id = Guid.NewGuid(),
            InterviewSlotId = slot.Id,
            InterviewerId = interviewer.Id
        };
        _dbContext.InterviewerAssignments.Add(assignment);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique (InterviewSlotId, InterviewerId) index caught a concurrent duplicate assignment.
            throw new ConflictException("This interviewer is already assigned to the interview slot.");
        }

        return new AssignmentDto(assignment.Id, slot.Id, interviewer.Id, interviewer.FullName, interviewer.Email);
    }

    public async Task RemoveAsync(Guid slotId, Guid interviewerId, CancellationToken cancellationToken = default)
    {
        var slot = await LoadManagedSlotAsync(slotId, cancellationToken);

        var assignment = await _dbContext.InterviewerAssignments
            .SingleOrDefaultAsync(a => a.InterviewSlotId == slot.Id && a.InterviewerId == interviewerId, cancellationToken)
            ?? throw new NotFoundException("Interviewer assignment not found.");

        _dbContext.InterviewerAssignments.Remove(assignment);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AssignedSlotDto>> ListMineAsync(CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.Interviewer)
        {
            throw new ForbiddenException("Only interviewers have assigned interview slots.");
        }

        var interviewerId = _currentUser.UserId;

        // Three flat queries assembled in memory: portable across providers (SQLite has no APPLY).
        var slots = await _dbContext.InterviewerAssignments
            .AsNoTracking()
            .Where(a => a.InterviewerId == interviewerId)
            .Select(a => new
            {
                a.InterviewSlot.Id,
                a.InterviewSlot.CampaignId,
                CampaignTitle = a.InterviewSlot.Campaign.Title,
                a.InterviewSlot.RoundNumber,
                a.InterviewSlot.StartTimeUtc,
                a.InterviewSlot.EndTimeUtc,
                a.InterviewSlot.Location,
                a.InterviewSlot.Capacity,
                a.InterviewSlot.BookedCount
            })
            .ToListAsync(cancellationToken);

        var slotIds = slots.Select(s => s.Id).ToList();

        var bookings = await _dbContext.Bookings
            .AsNoTracking()
            .Where(b => slotIds.Contains(b.InterviewSlotId) && b.Status == BookingStatus.Active)
            .Select(b => new
            {
                b.InterviewSlotId,
                b.RoundNumber,
                b.ApplicationId,
                b.Application.ApplicantId,
                ApplicantName = b.Application.Applicant.FullName,
                ApplicantEmail = b.Application.Applicant.Email,
                b.Application.Applicant.StudentCode,
                b.Application.Motivation,
                b.Application.PortfolioUrl,
                b.Application.Status
            })
            .ToListAsync(cancellationToken);

        var applicationIds = bookings.Select(b => b.ApplicationId).Distinct().ToList();
        var myEvaluations = (await _dbContext.Evaluations
                .AsNoTracking()
                .Where(e => e.InterviewerId == interviewerId && applicationIds.Contains(e.ApplicationId))
                .Select(e => new { e.ApplicationId, e.RoundNumber })
                .ToListAsync(cancellationToken))
            .Select(e => (e.ApplicationId, e.RoundNumber))
            .ToHashSet();

        var bookingsBySlot = bookings.ToLookup(b => b.InterviewSlotId);

        return slots
            .OrderBy(s => s.StartTimeUtc)
            .Select(s => new AssignedSlotDto(
                s.Id,
                s.CampaignId,
                s.CampaignTitle,
                s.RoundNumber,
                s.StartTimeUtc,
                s.EndTimeUtc,
                s.Location,
                s.Capacity,
                s.BookedCount,
                bookingsBySlot[s.Id]
                    .OrderBy(b => b.ApplicantName, StringComparer.Ordinal)
                    .Select(b => new SlotApplicantDto(
                        b.ApplicationId,
                        b.ApplicantId,
                        b.ApplicantName,
                        b.ApplicantEmail,
                        b.StudentCode,
                        b.Motivation,
                        b.PortfolioUrl,
                        b.Status,
                        myEvaluations.Contains((b.ApplicationId, b.RoundNumber))))
                    .ToList()))
            .ToList();
    }

    private async Task<ManagedSlot> LoadManagedSlotAsync(Guid slotId, CancellationToken cancellationToken)
    {
        var slot = await _dbContext.InterviewSlots
            .AsNoTracking()
            .Where(s => s.Id == slotId)
            .Select(s => new ManagedSlot(s.Id, s.Campaign.ClubId, s.StartTimeUtc, s.EndTimeUtc))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.");

        switch (_currentUser.Role)
        {
            case UserRole.Admin:
                break;
            case UserRole.ClubManager when _currentUser.ClubId == slot.ClubId:
                break;
            case UserRole.ClubManager:
                throw new ForbiddenException("You can only access data of your own club.");
            default:
                throw new ForbiddenException("Only club managers and admins can manage interviewer assignments.");
        }

        return slot;
    }

    private sealed record ManagedSlot(Guid Id, Guid ClubId, DateTime StartTimeUtc, DateTime EndTimeUtc);
}
