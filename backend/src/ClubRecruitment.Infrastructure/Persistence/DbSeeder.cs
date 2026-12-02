using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Infrastructure.Persistence;

public static class DbSeeder
{
    public const string DemoPassword = "Password123!";

    public static readonly Guid DemoClubId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid DemoCampaignId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid DemoAdminId = Guid.Parse("33333333-3333-3333-3333-333333333301");
    public static readonly Guid DemoManagerId = Guid.Parse("33333333-3333-3333-3333-333333333302");
    public static readonly Guid DemoInterviewerId = Guid.Parse("33333333-3333-3333-3333-333333333303");
    public static readonly Guid DemoApplicantId = Guid.Parse("33333333-3333-3333-3333-333333333304");
    public static readonly Guid DemoSlotRound1Id = Guid.Parse("44444444-4444-4444-4444-444444444401");
    public static readonly Guid DemoSlotRound2Id = Guid.Parse("44444444-4444-4444-4444-444444444402");

    public static async Task SeedAsync(AppDbContext db, IPasswordHasher passwordHasher, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        if (!await db.Clubs.AnyAsync(c => c.Id == DemoClubId, cancellationToken))
        {
            db.Clubs.Add(new Club
            {
                Id = DemoClubId,
                Name = "CLB Truyền thông",
                Slug = "clb-truyen-thong",
                Description = "Câu lạc bộ truyền thông và sáng tạo nội dung FPTU.",
                IsActive = true,
                CreatedAtUtc = now
            });
        }

        var passwordHash = passwordHasher.HashPassword(DemoPassword);

        await EnsureUserAsync(db, new User
        {
            Id = DemoAdminId,
            Email = "admin@clubpass.vn",
            PasswordHash = passwordHash,
            FullName = "Quản trị hệ thống",
            Role = UserRole.Admin,
            CreatedAtUtc = now
        }, cancellationToken);

        await EnsureUserAsync(db, new User
        {
            Id = DemoManagerId,
            Email = "manager@clubpass.vn",
            PasswordHash = passwordHash,
            FullName = "Trưởng ban tuyển CLB",
            Role = UserRole.ClubManager,
            ClubId = DemoClubId,
            CreatedAtUtc = now
        }, cancellationToken);

        await EnsureUserAsync(db, new User
        {
            Id = DemoInterviewerId,
            Email = "interviewer@clubpass.vn",
            PasswordHash = passwordHash,
            FullName = "Trần Minh (Người đánh giá)",
            Role = UserRole.Interviewer,
            ClubId = DemoClubId,
            CreatedAtUtc = now
        }, cancellationToken);

        await EnsureUserAsync(db, new User
        {
            Id = DemoApplicantId,
            Email = "applicant@clubpass.vn",
            PasswordHash = passwordHash,
            FullName = "Trần Bảo Ngọc (Ứng viên)",
            StudentCode = "SE180123",
            Phone = "0901234567",
            Role = UserRole.Applicant,
            CreatedAtUtc = now
        }, cancellationToken);

        if (!await db.Campaigns.AnyAsync(c => c.Id == DemoCampaignId, cancellationToken))
        {
            db.Campaigns.Add(new Campaign
            {
                Id = DemoCampaignId,
                ClubId = DemoClubId,
                Title = "Đợt tuyển thành viên Thu 2026",
                Description = "Tuyển thành viên mới với 2 vòng phỏng vấn: Vòng 1 làm quen & tư duy, Vòng 2 phỏng vấn chuyên môn.",
                Status = CampaignStatus.Open,
                ApplicationDeadlineUtc = now.AddDays(30),
                Round1Title = "Phỏng vấn Vòng 1 — Làm quen & Tư duy",
                Round2Title = "Phỏng vấn Vòng 2 — Chuyên môn",
                CreatedAtUtc = now
            });
        }

        if (!await db.InterviewSlots.AnyAsync(s => s.Id == DemoSlotRound1Id, cancellationToken))
        {
            db.InterviewSlots.Add(new InterviewSlot
            {
                Id = DemoSlotRound1Id,
                CampaignId = DemoCampaignId,
                RoundNumber = 1,
                StartTimeUtc = now.Date.AddDays(3).AddHours(2),
                EndTimeUtc = now.Date.AddDays(3).AddHours(3),
                Location = "Phòng 203 — Tòa Alpha",
                Capacity = 2,
                BookedCount = 0,
                CreatedAtUtc = now
            });
        }

        if (!await db.InterviewSlots.AnyAsync(s => s.Id == DemoSlotRound2Id, cancellationToken))
        {
            db.InterviewSlots.Add(new InterviewSlot
            {
                Id = DemoSlotRound2Id,
                CampaignId = DemoCampaignId,
                RoundNumber = 2,
                StartTimeUtc = now.Date.AddDays(7).AddHours(3),
                EndTimeUtc = now.Date.AddDays(7).AddHours(4),
                Location = "Phòng 305 — Tòa Beta",
                Capacity = 2,
                BookedCount = 0,
                CreatedAtUtc = now
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        if (!await db.InterviewerAssignments.AnyAsync(a => a.InterviewSlotId == DemoSlotRound1Id && a.InterviewerId == DemoInterviewerId, cancellationToken))
        {
            db.InterviewerAssignments.Add(new InterviewerAssignment
            {
                InterviewSlotId = DemoSlotRound1Id,
                InterviewerId = DemoInterviewerId,
                CreatedAtUtc = now
            });
        }

        if (!await db.InterviewerAssignments.AnyAsync(a => a.InterviewSlotId == DemoSlotRound2Id && a.InterviewerId == DemoInterviewerId, cancellationToken))
        {
            db.InterviewerAssignments.Add(new InterviewerAssignment
            {
                InterviewSlotId = DemoSlotRound2Id,
                InterviewerId = DemoInterviewerId,
                CreatedAtUtc = now
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureUserAsync(AppDbContext db, User user, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == user.Id || u.Email == user.Email, cancellationToken))
        {
            db.Users.Add(user);
        }
    }
}
