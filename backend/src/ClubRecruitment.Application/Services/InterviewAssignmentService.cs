using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Assignments;
using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T13: CLUB_MANAGER (or SYSTEM_ADMIN) assigns ACTIVE INTERVIEWER permissions of the club to interview slots;
/// one person is never in two overlapping slots, across clubs. Interviewers read their own schedule.
/// </summary>
public sealed class InterviewAssignmentService(
    IAppDbContext db,
    IDatabaseErrors databaseErrors,
    ClubAccessService access,
    TimeProvider timeProvider)
{
    public const string AssignmentNotFound = "ASSIGNMENT_NOT_FOUND";
    public const string AlreadyAssigned = "ALREADY_ASSIGNED";
    public const string TimeConflict = "INTERVIEWER_TIME_CONFLICT";
    public const string PermissionInvalid = "INTERVIEWER_PERMISSION_INVALID";
    private const string ActiveSlotInterviewerIndex = "UX_InterviewAssignments_ActiveSlotInterviewer";
    private const int MaxScheduleDays = 90;
    private const int DefaultScheduleDays = 30;

    public async Task<List<AssignmentResponse>> ListForSlotAsync(Guid slotId)
    {
        var slot = await FindSlotAsync(slotId);
        await access.RequireClubRoleAsync(slot.ClubId, StaffRole.ClubManager, StaffRole.Recruiter);

        return await db.InterviewAssignments.AsNoTracking()
            .Where(a => a.SlotId == slotId)
            .OrderBy(a => a.AssignedAt)
            .ThenBy(a => a.Id)
            .Select(a => AssignmentResponse.From(a))
            .ToListAsync();
    }

    public async Task<AssignmentResponse> AssignAsync(Guid slotId, AssignInterviewerRequest request)
    {
        var slot = await FindSlotAsync(slotId);
        var assignedBy = await access.RequireClubRoleAsync(slot.ClubId, StaffRole.ClubManager);
        if (slot.CampaignStatus == CampaignStatus.Cancelled)
        {
            throw ApiException.Conflict(InterviewSlotService.CampaignCancelled, "Đợt tuyển đã bị hủy.");
        }

        if (slot.Status == SlotStatus.Cancelled)
        {
            throw ApiException.Conflict(InterviewSlotService.SlotCancelled, "Ca phỏng vấn đã bị hủy.");
        }

        if (request.PermissionId is not { } permissionId)
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]> { ["permissionId"] = ["Bắt buộc chọn người phỏng vấn."] });
        }

        var email = await db.ClubUserPermissions.AsNoTracking()
            .Where(p => p.Id == permissionId && p.ClubId == slot.ClubId && p.Role == StaffRole.Interviewer &&
                        p.Status == PermissionStatus.Active)
            .Select(p => p.Email)
            .FirstOrDefaultAsync()
            ?? throw ApiException.BadRequest(PermissionInvalid,
                "Người được chọn không có quyền INTERVIEWER đang hiệu lực trong CLB này.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var assignment = new InterviewAssignment
        {
            Id = Guid.CreateVersion7(),
            SlotId = slotId,
            PermissionId = permissionId,
            InterviewerEmail = email,
            AssignedBy = assignedBy,
            AssignedAt = now
        };

        await using var transaction = await db.Database.BeginTransactionAsync();
        // Serializes assignments of one person (in any club) so the overlap check below cannot race.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({email}, 0))");

        if (await db.InterviewAssignments.AnyAsync(a =>
                a.SlotId == slotId && a.InterviewerEmail == email && a.Status == AssignmentStatus.Active))
        {
            throw ApiException.Conflict(AlreadyAssigned, "Người này đã được phân công vào ca này.");
        }

        var conflicting = await db.InterviewAssignments.AsNoTracking()
            .Where(a => a.InterviewerEmail == email && a.Status == AssignmentStatus.Active &&
                        a.Permission.Status == PermissionStatus.Active &&
                        a.Slot.Status == SlotStatus.Active &&
                        a.Slot.Campaign.Status != CampaignStatus.Cancelled && a.SlotId != slotId &&
                        a.Slot.StartAt < slot.EndAt && a.Slot.EndAt > slot.StartAt)
            .Select(a => (Guid?)a.SlotId)
            .FirstOrDefaultAsync();
        if (conflicting is { } conflictingSlotId)
        {
            throw ApiException.Conflict(TimeConflict, "Người phỏng vấn đã có ca khác trùng giờ.",
                new { conflictingSlotId });
        }

        db.InterviewAssignments.Add(assignment);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (databaseErrors.IsUniqueViolation(exception, ActiveSlotInterviewerIndex))
        {
            throw ApiException.Conflict(AlreadyAssigned, "Người này đã được phân công vào ca này.");
        }

        await transaction.CommitAsync();
        return AssignmentResponse.From(assignment);
    }

    /// <summary>Soft cancel; already cancelled is a success and keeps the first who/when.</summary>
    public async Task CancelAsync(Guid assignmentId)
    {
        var clubId = await db.InterviewAssignments.AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => (Guid?)a.Slot.Campaign.ClubId)
            .FirstOrDefaultAsync()
            ?? throw ApiException.NotFound(AssignmentNotFound, "Không tìm thấy phân công.");
        var cancelledBy = await access.RequireClubRoleAsync(clubId, StaffRole.ClubManager);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        await db.InterviewAssignments
            .Where(a => a.Id == assignmentId && a.Status == AssignmentStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(a => a.Status, AssignmentStatus.Cancelled)
                .SetProperty(a => a.CancelledBy, cancelledBy)
                .SetProperty(a => a.CancelledAt, now));
    }

    /// <summary>
    /// The caller's active interviews overlapping [from, to), only while their INTERVIEWER grant is active.
    /// Defaults to the next 30 days from today (UTC); at most 90 days.
    /// </summary>
    public async Task<List<ScheduleItemResponse>> GetMyScheduleAsync(DateTime? from, DateTime? to)
    {
        var email = access.GetCurrentEmail();
        var start = from is { } f ? Utc(f) : timeProvider.GetUtcNow().UtcDateTime.Date;
        var end = to is { } t ? Utc(t) : start.AddDays(DefaultScheduleDays);
        if (end <= start || end - start > TimeSpan.FromDays(MaxScheduleDays))
        {
            throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.",
                new Dictionary<string, string[]>
                {
                    ["to"] = [$"Khoảng thời gian phải sau 'from' và không quá {MaxScheduleDays} ngày."]
                });
        }

        return await db.InterviewAssignments.AsNoTracking()
            .Where(a => a.InterviewerEmail == email && a.Status == AssignmentStatus.Active &&
                        a.Permission.Status == PermissionStatus.Active &&
                        a.Slot.Status == SlotStatus.Active &&
                        a.Slot.Campaign.Status != CampaignStatus.Cancelled &&
                        a.Slot.StartAt < end && a.Slot.EndAt > start)
            .OrderBy(a => a.Slot.StartAt)
            .ThenBy(a => a.Id)
            .Select(a => new ScheduleItemResponse(
                a.Id, a.SlotId, a.Slot.StartAt, a.Slot.EndAt, a.Slot.Mode, a.Slot.Location, a.Slot.MeetUrl,
                a.Slot.CampaignId, a.Slot.Campaign.Title, a.Slot.Campaign.ClubId, a.Slot.Campaign.Club.Name))
            .ToListAsync();
    }

    private static DateTime Utc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value
    };

    private async Task<SlotTarget> FindSlotAsync(Guid slotId) =>
        await db.InterviewSlots.AsNoTracking()
            .Where(s => s.Id == slotId)
            .Select(s => new SlotTarget(s.Campaign.ClubId, s.Campaign.Status, s.Status, s.StartAt, s.EndAt))
            .FirstOrDefaultAsync()
        ?? throw ApiException.NotFound(InterviewSlotService.SlotNotFound, "Không tìm thấy ca phỏng vấn.");

    private sealed record SlotTarget(
        Guid ClubId, CampaignStatus CampaignStatus, SlotStatus Status, DateTime StartAt, DateTime EndAt);
}
