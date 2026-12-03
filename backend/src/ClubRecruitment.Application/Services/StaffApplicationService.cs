using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Applications;
using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Bookings;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T8 (staff side): CLUB_MANAGER and RECRUITER see every application of their club's campaigns. An INTERVIEWER
/// sees only applications with an ACTIVE booking in a slot they are ACTIVELY assigned to (T13), and never the
/// internal notes. Rights are read from the database on every call.
/// </summary>
public sealed class StaffApplicationService(IAppDbContext db, ClubAccessService access)
{
    public const string ApplicationNotFound = "APPLICATION_NOT_FOUND";
    public const string ApplicationForbidden = "APPLICATION_FORBIDDEN";

    public async Task<List<ApplicationSummaryResponse>> ListAsync(Guid campaignId, string? search)
    {
        var clubId = await db.RecruitmentCampaigns.AsNoTracking()
                         .Where(c => c.Id == campaignId)
                         .Select(c => (Guid?)c.ClubId)
                         .FirstOrDefaultAsync()
                     ?? throw ApiException.NotFound(ApplicationService.CampaignNotFound, "Không tìm thấy đợt tuyển.");
        var caller = await access.RequireClubCallerAsync(clubId, StaffRole.ClubManager, StaffRole.Recruiter,
            StaffRole.Interviewer);

        var query = Visible(db.Applications.AsNoTracking().Where(a => a.CampaignId == campaignId), caller);
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = db.WhereMatches(query, search);
        }

        return await query
            .OrderBy(a => a.SubmittedAt)
            .ThenBy(a => a.Id)
            .Select(a => new ApplicationSummaryResponse(
                a.Id, a.CampaignId, a.FullName, a.StudentId, a.Major, a.Semester, a.Email, a.PhoneNumber,
                a.FacebookUrl, a.SubmittedAt,
                db.RoundResults.Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Screening)
                    .Select(r => (RoundDecision?)r.Decision).FirstOrDefault(),
                db.RoundResults.Any(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Screening && r.IsPublished),
                db.InterviewInvitations.Any(i => i.ApplicationId == a.Id && i.Status == InvitationStatus.Active),
                db.InterviewBookings.Where(b => b.ApplicationId == a.Id && b.Status == BookingStatus.Active)
                    .Select(b => (Guid?)b.SlotId).FirstOrDefault(),
                db.InterviewBookings.Where(b => b.ApplicationId == a.Id && b.Status == BookingStatus.Active)
                    .Select(b => (DateTime?)b.Slot.StartAt).FirstOrDefault(),
                db.RoundResults.Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Interview)
                    .Select(r => (RoundDecision?)r.Decision).FirstOrDefault(),
                db.RoundResults.Any(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Interview && r.IsPublished)))
            .ToListAsync();
    }

    public async Task<ApplicationDetailResponse> GetAsync(Guid applicationId)
    {
        var caller = await RequireViewAsync(applicationId);
        var internalNotes = caller.SeesAllApplications;
        return await db.Applications.AsNoTracking()
            .Where(a => a.Id == applicationId)
            .Select(a => new ApplicationDetailResponse(
                a.Id, a.CampaignId, a.Campaign.Title, a.Campaign.ClubId, a.Campaign.Club.Name,
                a.FullName, a.StudentId, a.Major, a.Semester, a.Email, a.PhoneNumber, a.FacebookUrl,
                a.ConsentVersion, a.ConsentText, a.ConsentedAt, a.SubmittedAt,
                db.RoundResults.Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Screening)
                    .Select(r => (RoundDecision?)r.Decision).FirstOrDefault(),
                internalNotes
                    ? db.RoundResults.Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Screening)
                        .Select(r => r.Note).FirstOrDefault()
                    : null,
                db.RoundResults.Any(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Screening && r.IsPublished),
                db.InterviewInvitations.Where(i => i.ApplicationId == a.Id && i.Status == InvitationStatus.Active)
                    .Select(i => (DateTime?)i.BookingDeadline).FirstOrDefault(),
                db.InterviewBookings.Where(b => b.ApplicationId == a.Id && b.Status == BookingStatus.Active)
                    .Select(b => new ApplicationBookingResponse(b.Id, b.SlotId, b.Slot.StartAt, b.Slot.EndAt,
                        b.Slot.Mode, b.Slot.Location, b.Slot.MeetUrl))
                    .FirstOrDefault(),
                db.RoundResults.Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Interview)
                    .Select(r => (RoundDecision?)r.Decision).FirstOrDefault(),
                internalNotes
                    ? db.RoundResults.Where(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Interview)
                        .Select(r => r.Note).FirstOrDefault()
                    : null,
                db.RoundResults.Any(r => r.ApplicationId == a.Id && r.RoundType == RoundType.Interview && r.IsPublished)))
            .SingleAsync();
    }

    /// <summary>
    /// The caller's roles in the application's club, when they may see this application: 404 when it does not
    /// exist, 403 (club rights) when the caller has no role in the club, 403 APPLICATION_FORBIDDEN for an
    /// INTERVIEWER not assigned to the applicant's booked slot. Reused by booking history and evaluations.
    /// </summary>
    public async Task<ClubCaller> RequireViewAsync(Guid applicationId)
    {
        var clubId = await db.Applications.AsNoTracking()
                         .Where(a => a.Id == applicationId)
                         .Select(a => (Guid?)a.Campaign.ClubId)
                         .FirstOrDefaultAsync()
                     ?? throw ApiException.NotFound(ApplicationNotFound, "Không tìm thấy hồ sơ.");
        var caller = await access.RequireClubCallerAsync(clubId, StaffRole.ClubManager, StaffRole.Recruiter,
            StaffRole.Interviewer);
        if (!caller.SeesAllApplications &&
            !await Visible(db.Applications.Where(a => a.Id == applicationId), caller).AnyAsync())
        {
            throw ApiException.Forbidden(ApplicationForbidden,
                "Bạn chỉ xem được hồ sơ thuộc ca phỏng vấn mình được phân công.");
        }

        return caller;
    }

    /// <summary>True when <paramref name="email"/> is ACTIVELY assigned to the slot the application is booked in.</summary>
    public IQueryable<ApplicationEntity> AssignedTo(IQueryable<ApplicationEntity> query, string email) =>
        query.Where(a => db.InterviewBookings.Any(b =>
            b.ApplicationId == a.Id && b.Status == BookingStatus.Active &&
            db.InterviewAssignments.Any(x =>
                x.SlotId == b.SlotId && x.InterviewerEmail == email &&
                x.Status == AssignmentStatus.Active &&
                x.Permission.Status == PermissionStatus.Active)));

    private IQueryable<ApplicationEntity> Visible(IQueryable<ApplicationEntity> query, ClubCaller caller) =>
        caller.SeesAllApplications ? query : AssignedTo(query, caller.Email);
}
