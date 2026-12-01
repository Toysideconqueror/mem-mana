using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.InterviewerAssignments;
using ClubRecruitment.Application.Interfaces.Services;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

public sealed class InterviewerAssignmentService(
    IAppDbContext dbContext,
    ICurrentUserContext currentUserContext) : IInterviewerAssignmentService
{
    public async Task<InterviewerAssignmentResponse> AssignInterviewerAsync(
        CreateInterviewerAssignmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var slot = await dbContext.InterviewSlots
            .AsNoTracking()
            .Include(s => s.Campaign)
                .ThenInclude(c => c!.Club)
            .FirstOrDefaultAsync(s => s.Id == request.SlotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.", "SLOT_NOT_FOUND");

        if (slot.Status == InterviewSlotStatus.CANCELLED)
        {
            throw new ConflictException("Cannot assign interviewer to a cancelled slot.", "SLOT_CANCELLED");
        }

        var actor = await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            slot.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        var interviewer = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.InterviewerUserId && u.IsActive, cancellationToken)
            ?? throw new NotFoundException("Interviewer user not found.", "INTERVIEWER_NOT_FOUND");

        var interviewerRoles = await StaffPermissionGuard.GetActiveClubRolesAsync(
            dbContext,
            interviewer,
            slot.Campaign.ClubId,
            cancellationToken);

        if (!interviewerRoles.Contains(ClubRole.INTERVIEWER))
        {
            throw new BadRequestException(
                "Target staff user does not hold active INTERVIEWER permission in this club.",
                "TARGET_NOT_INTERVIEWER");
        }

        if (request.ApplicationId.HasValue)
        {
            var appValid = await dbContext.Applications
                .AsNoTracking()
                .AnyAsync(a => a.Id == request.ApplicationId.Value && a.CampaignId == slot.CampaignId, cancellationToken);
            if (!appValid)
            {
                throw new BadRequestException("Application does not belong to this campaign.", "INVALID_ASSIGNMENT_APPLICATION");
            }
        }

        // Overlap check against ANY other active non-cancelled slot for this interviewer
        var hasOverlap = await dbContext.InterviewAssignments
            .AsNoTracking()
            .Where(a => a.InterviewerUserId == interviewer.Id
                && a.IsActive
                && a.SlotId != slot.Id
                && a.Slot != null
                && a.Slot.Status != InterviewSlotStatus.CANCELLED
                && a.Slot.StartAtUtc < slot.EndAtUtc
                && slot.StartAtUtc < a.Slot.EndAtUtc)
            .AnyAsync(cancellationToken);

        if (hasOverlap)
        {
            throw new ConflictException(
                "Interviewer is already assigned to an overlapping interview slot.",
                "INTERVIEWER_SCHEDULE_CONFLICT");
        }

        var duplicateSameSlot = await dbContext.InterviewAssignments
            .AsNoTracking()
            .AnyAsync(
                a => a.SlotId == slot.Id
                    && a.InterviewerUserId == interviewer.Id
                    && a.ApplicationId == request.ApplicationId
                    && a.IsActive,
                cancellationToken);

        if (duplicateSameSlot)
        {
            throw new ConflictException("Interviewer is already assigned to this slot.", "ASSIGNMENT_ALREADY_EXISTS");
        }

        var assignment = new InterviewAssignment
        {
            Id = Guid.NewGuid(),
            SlotId = slot.Id,
            InterviewerUserId = interviewer.Id,
            ApplicationId = request.ApplicationId,
            AssignedByUserId = actor.Id,
            AssignedAtUtc = DateTime.UtcNow,
            IsActive = true
        };

        dbContext.InterviewAssignments.Add(assignment);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new InterviewerAssignmentResponse(
            assignment.Id,
            slot.Id,
            slot.CampaignId,
            slot.Campaign.Club?.Name ?? string.Empty,
            slot.Campaign.Title,
            slot.StartAtUtc,
            slot.EndAtUtc,
            slot.Mode,
            slot.LocationOrLink,
            interviewer.Id,
            interviewer.Email ?? string.Empty,
            interviewer.FullName,
            assignment.ApplicationId,
            assignment.IsActive,
            assignment.AssignedAtUtc);
    }

    public async Task RevokeAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken = default)
    {
        var assignment = await dbContext.InterviewAssignments
            .Include(a => a.Slot)
                .ThenInclude(s => s!.Campaign)
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken)
            ?? throw new NotFoundException("Assignment not found.", "ASSIGNMENT_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            assignment.Slot!.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        if (assignment.IsActive)
        {
            assignment.IsActive = false;
            assignment.RevokedAtUtc = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<InterviewerAssignmentResponse>> GetMyScheduleAsync(
        CancellationToken cancellationToken = default)
    {
        var user = await StaffPermissionGuard.RequireActiveStaffAsync(dbContext, currentUserContext, cancellationToken);
        var accessibleClubIds = await StaffPermissionGuard.GetAccessibleClubIdsAsync(dbContext, user, cancellationToken);

        return await dbContext.InterviewAssignments
            .AsNoTracking()
            .Where(a => a.InterviewerUserId == user.Id
                && a.IsActive
                && a.Slot != null
                && a.Slot.Status != InterviewSlotStatus.CANCELLED
                && a.Slot.Campaign != null
                && accessibleClubIds.Contains(a.Slot.Campaign.ClubId))
            .OrderBy(a => a.Slot!.StartAtUtc)
            .Select(a => new InterviewerAssignmentResponse(
                a.Id,
                a.SlotId,
                a.Slot!.CampaignId,
                a.Slot.Campaign!.Club != null ? a.Slot.Campaign.Club.Name : string.Empty,
                a.Slot.Campaign.Title,
                a.Slot.StartAtUtc,
                a.Slot.EndAtUtc,
                a.Slot.Mode,
                a.Slot.LocationOrLink,
                user.Id,
                user.Email ?? string.Empty,
                user.FullName,
                a.ApplicationId,
                a.IsActive,
                a.AssignedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<InterviewerAssignmentResponse>> GetSlotAssignmentsAsync(
        Guid slotId,
        CancellationToken cancellationToken = default)
    {
        var slot = await dbContext.InterviewSlots
            .AsNoTracking()
            .Include(s => s.Campaign)
                .ThenInclude(c => c!.Club)
            .FirstOrDefaultAsync(s => s.Id == slotId, cancellationToken)
            ?? throw new NotFoundException("Interview slot not found.", "SLOT_NOT_FOUND");

        await StaffPermissionGuard.RequireClubRoleAsync(
            dbContext,
            currentUserContext,
            slot.Campaign!.ClubId,
            [ClubRole.CLUB_MANAGER, ClubRole.RECRUITER],
            cancellationToken);

        return await dbContext.InterviewAssignments
            .AsNoTracking()
            .Where(a => a.SlotId == slotId && a.IsActive && a.Interviewer != null)
            .OrderBy(a => a.AssignedAtUtc)
            .Select(a => new InterviewerAssignmentResponse(
                a.Id,
                slot.Id,
                slot.CampaignId,
                slot.Campaign.Club != null ? slot.Campaign.Club.Name : string.Empty,
                slot.Campaign.Title,
                slot.StartAtUtc,
                slot.EndAtUtc,
                slot.Mode,
                slot.LocationOrLink,
                a.InterviewerUserId,
                a.Interviewer!.Email ?? string.Empty,
                a.Interviewer.FullName,
                a.ApplicationId,
                a.IsActive,
                a.AssignedAtUtc))
            .ToListAsync(cancellationToken);
    }
}
