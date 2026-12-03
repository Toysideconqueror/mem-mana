using ClubRecruitment.Application.Common;
using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.DTOs.Slots;
using ClubRecruitment.Domain.Entities.Bookings;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Services;

/// <summary>
/// T12: CLUB_MANAGER (or SYSTEM_ADMIN) creates, edits and soft-cancels interview slots of a campaign of their
/// club; RECRUITER can list them. Rights are read from the database on every request (ClubAccessService).
/// </summary>
public sealed class InterviewSlotService(
    IAppDbContext db, ClubAccessService access, BookingService bookings, TimeProvider timeProvider)
{
    public const string SlotNotFound = "SLOT_NOT_FOUND";
    public const string SlotCancelled = "SLOT_CANCELLED";
    public const string CampaignCancelled = "CAMPAIGN_CANCELLED";
    public const string CapacityBelowBookings = "SLOT_CAPACITY_BELOW_BOOKINGS";

    public async Task<List<SlotResponse>> ListAsync(Guid campaignId, SlotStatus? status)
    {
        var campaign = await FindCampaignAsync(campaignId);
        await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager, StaffRole.Recruiter);

        var query = db.InterviewSlots.AsNoTracking().Where(slot => slot.CampaignId == campaignId);
        if (status is not null)
        {
            query = query.Where(slot => slot.Status == status);
        }

        return await query
            .OrderBy(slot => slot.StartAt)
            .ThenBy(slot => slot.Id)
            .Select(slot => SlotResponse.From(slot))
            .ToListAsync();
    }

    public async Task<SlotResponse> CreateAsync(Guid campaignId, SlotRequest request)
    {
        var campaign = await FindCampaignAsync(campaignId);
        var createdBy = await access.RequireClubRoleAsync(campaign.ClubId, StaffRole.ClubManager);
        EnsureNotCancelled(campaign.Status);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var valid = Validate(request, now);

        var slot = new InterviewSlot
        {
            Id = Guid.CreateVersion7(),
            CampaignId = campaignId,
            StartAt = valid.StartAt,
            EndAt = valid.EndAt,
            Capacity = valid.Capacity,
            Mode = valid.Mode,
            Location = valid.Location,
            MeetUrl = valid.MeetUrl,
            Note = valid.Note,
            CreatedBy = createdBy,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.InterviewSlots.Add(slot);
        await db.SaveChangesAsync();
        return SlotResponse.From(slot);
    }

    /// <summary>Full replace of an ACTIVE slot. A slot cancelled meanwhile is not edited (409).</summary>
    public async Task<SlotResponse> UpdateAsync(Guid slotId, SlotRequest request)
    {
        var target = await FindSlotAsync(slotId);
        await access.RequireClubRoleAsync(target.ClubId, StaffRole.ClubManager);
        EnsureNotCancelled(target.CampaignStatus);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var valid = Validate(request, now);

        // The slot row lock makes the seat count exact: no booking (T14) can slip in between.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "InterviewSlots" WHERE "Id" = {slotId} FOR UPDATE""");
        var booked = await db.InterviewBookings.CountAsync(b => b.SlotId == slotId && b.Status == BookingStatus.Active);
        if (valid.Capacity < booked)
        {
            throw ApiException.Conflict(CapacityBelowBookings,
                $"Ca đã có {booked} người đặt, sức chứa không được nhỏ hơn số đó.", new { bookedCount = booked });
        }

        // Conditional on ACTIVE, so an edit racing a cancel can never bring the slot back or change it after.
        var updated = await db.InterviewSlots
            .Where(slot => slot.Id == slotId && slot.Status == SlotStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(slot => slot.StartAt, valid.StartAt)
                .SetProperty(slot => slot.EndAt, valid.EndAt)
                .SetProperty(slot => slot.Capacity, valid.Capacity)
                .SetProperty(slot => slot.Mode, valid.Mode)
                .SetProperty(slot => slot.Location, valid.Location)
                .SetProperty(slot => slot.MeetUrl, valid.MeetUrl)
                .SetProperty(slot => slot.Note, valid.Note)
                .SetProperty(slot => slot.UpdatedAt, now));
        if (updated == 0)
        {
            throw ApiException.Conflict(SlotCancelled, "Ca phỏng vấn đã bị hủy, không thể sửa.");
        }

        await transaction.CommitAsync();
        return SlotResponse.From(await db.InterviewSlots.AsNoTracking().SingleAsync(slot => slot.Id == slotId));
    }

    /// <summary>
    /// Soft cancel; already cancelled is a success and keeps the first who/when. The slot's ACTIVE bookings are
    /// cancelled in the same transaction (logged in BookingHistory) so those applicants can book another slot.
    /// </summary>
    public async Task CancelAsync(Guid slotId)
    {
        var target = await FindSlotAsync(slotId);
        var cancelledBy = await access.RequireClubRoleAsync(target.ClubId, StaffRole.ClubManager);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        await using var transaction = await db.Database.BeginTransactionAsync();
        var cancelled = await db.InterviewSlots
            .Where(slot => slot.Id == slotId && slot.Status == SlotStatus.Active)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(slot => slot.Status, SlotStatus.Cancelled)
                .SetProperty(slot => slot.CancelledBy, cancelledBy)
                .SetProperty(slot => slot.CancelledAt, now)
                .SetProperty(slot => slot.UpdatedAt, now));
        if (cancelled > 0)
        {
            await bookings.CancelBookingsOfSlotAsync(slotId, cancelledBy, now);
        }

        await transaction.CommitAsync();
    }

    private async Task<(Guid ClubId, CampaignStatus Status)> FindCampaignAsync(Guid campaignId)
    {
        var campaign = await db.RecruitmentCampaigns.AsNoTracking()
            .Where(c => c.Id == campaignId)
            .Select(c => new { c.ClubId, c.Status })
            .FirstOrDefaultAsync();
        return campaign is null
            ? throw ApiException.NotFound(ApplicationService.CampaignNotFound, "Không tìm thấy đợt tuyển.")
            : (campaign.ClubId, campaign.Status);
    }

    private async Task<(Guid ClubId, CampaignStatus CampaignStatus)> FindSlotAsync(Guid slotId)
    {
        var slot = await db.InterviewSlots.AsNoTracking()
            .Where(s => s.Id == slotId)
            .Select(s => new { s.Campaign.ClubId, s.Campaign.Status })
            .FirstOrDefaultAsync();
        return slot is null
            ? throw ApiException.NotFound(SlotNotFound, "Không tìm thấy ca phỏng vấn.")
            : (slot.ClubId, slot.Status);
    }

    private static void EnsureNotCancelled(CampaignStatus status)
    {
        if (status == CampaignStatus.Cancelled)
        {
            throw ApiException.Conflict(CampaignCancelled, "Đợt tuyển đã bị hủy.");
        }
    }

    private sealed record ValidSlot(
        DateTime StartAt, DateTime EndAt, int Capacity, SlotMode Mode, string? Location, string? MeetUrl, string? Note);

    /// <summary>Checks every field and reports all problems at once as 400 VALIDATION_ERROR (field → messages).</summary>
    private static ValidSlot Validate(SlotRequest request, DateTime now)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.StartAt is null)
        {
            errors["startAt"] = ["Giờ bắt đầu là bắt buộc."];
        }
        else if (request.StartAt <= now)
        {
            errors["startAt"] = ["Giờ bắt đầu phải ở tương lai."];
        }

        if (request.EndAt is null)
        {
            errors["endAt"] = ["Giờ kết thúc là bắt buộc."];
        }
        else if (request.StartAt is not null && request.EndAt <= request.StartAt)
        {
            errors["endAt"] = ["Giờ kết thúc phải sau giờ bắt đầu."];
        }

        if (request.Capacity is null or <= 0)
        {
            errors["capacity"] = ["Sức chứa phải lớn hơn 0."];
        }

        SlotMode? mode = request.Mode switch
        {
            "IN_PERSON" => SlotMode.InPerson,
            "ONLINE" => SlotMode.Online,
            _ => null
        };
        if (mode is null)
        {
            errors["mode"] = ["Hình thức phải là IN_PERSON hoặc ONLINE."];
        }

        var location = Clean(request.Location);
        var meetUrl = Clean(request.MeetUrl);
        if (mode == SlotMode.InPerson)
        {
            meetUrl = null;
            if (location is null or { Length: > 300 })
            {
                errors["location"] = ["Ca trực tiếp cần địa điểm (tối đa 300 ký tự)."];
            }
        }
        else if (mode == SlotMode.Online)
        {
            location = null;
            if (meetUrl is null || meetUrl.Length > 500 || !IsHttpsUrl(meetUrl))
            {
                errors["meetUrl"] = ["Ca trực tuyến cần link Meet bắt đầu bằng https:// (tối đa 500 ký tự)."];
            }
        }

        var note = Clean(request.Note);
        if (note is { Length: > 1000 })
        {
            errors["note"] = ["Ghi chú tối đa 1000 ký tự."];
        }

        return errors.Count > 0
            ? throw ApiException.BadRequest(ErrorCodes.ValidationError, "Dữ liệu gửi lên không hợp lệ.", errors)
            : new ValidSlot(request.StartAt!.Value, request.EndAt!.Value, request.Capacity!.Value, mode!.Value,
                location, meetUrl, note);
    }

    private static bool IsHttpsUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
