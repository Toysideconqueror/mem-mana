using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T12 schema: the database refuses impossible slots, so T14 booking can trust them.</summary>
public sealed class InterviewSlotSchemaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task ValidSlots_AreStoredWithUpperSnakeModeAndStatus()
    {
        var online = await SlotAsync(slot => { slot.Mode = SlotMode.Online; slot.Location = null; slot.MeetUrl = "https://meet.google.com/abc-defg-hij"; });
        await SaveAsync(online);
        await SaveAsync(await SlotAsync());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Database
            .SqlQuery<string>($"""SELECT "Mode" || '/' || "Status" AS "Value" FROM "InterviewSlots" WHERE "Id" = {online.Id}""")
            .SingleAsync();
        Assert.Equal("ONLINE/ACTIVE", stored);
    }

    public static TheoryData<string, Action<InterviewSlot>> InvalidSlots => new()
    {
        { "CK_InterviewSlots_StartBeforeEnd", slot => slot.EndAt = slot.StartAt },
        { "CK_InterviewSlots_StartBeforeEnd", slot => slot.EndAt = slot.StartAt.AddMinutes(-1) },
        { "CK_InterviewSlots_CapacityPositive", slot => slot.Capacity = 0 },
        { "CK_InterviewSlots_CapacityPositive", slot => slot.Capacity = -3 },
        { "CK_InterviewSlots_ModeDetails", slot => slot.Location = null },
        { "CK_InterviewSlots_ModeDetails", slot => slot.Location = "   " },
        { "CK_InterviewSlots_ModeDetails", slot => { slot.Mode = SlotMode.Online; slot.MeetUrl = null; } },
        { "CK_InterviewSlots_ModeDetails", slot => { slot.Mode = SlotMode.Online; slot.MeetUrl = "http://meet.google.com/x"; } },
        { "CK_InterviewSlots_ModeDetails", slot => { slot.Mode = SlotMode.Online; slot.MeetUrl = "javascript:alert(1)"; } },
        { "CK_InterviewSlots_CancelAudit", slot => slot.Status = SlotStatus.Cancelled },
        { "CK_InterviewSlots_CancelAudit", slot => { slot.Status = SlotStatus.Cancelled; slot.CancelledAt = DateTime.UtcNow; } },
        { "CK_InterviewSlots_CancelAudit", slot => slot.CancelledBy = "manager@gmail.com" }
    };

    [Theory]
    [MemberData(nameof(InvalidSlots))]
    public async Task InvalidSlot_IsRejectedByTheDatabase(string constraint, Action<InterviewSlot> breakIt)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(async () => await SaveAsync(await SlotAsync(breakIt)));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, postgres.SqlState);
        Assert.Equal(constraint, postgres.ConstraintName);
    }

    [Fact]
    public async Task CancelledSlot_WithAudit_IsStored()
    {
        await SaveAsync(await SlotAsync(slot =>
        {
            slot.Status = SlotStatus.Cancelled;
            slot.CancelledAt = DateTime.UtcNow;
            slot.CancelledBy = "manager@gmail.com";
        }));
    }

    [Fact]
    public async Task Campaign_WithSlots_CannotBeDeleted()
    {
        var slot = await SlotAsync();
        await SaveAsync(slot);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Rounds cascade with the campaign; only the slot FK may block this delete.
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlAsync($"""DELETE FROM "RecruitmentCampaigns" WHERE "Id" = {slot.CampaignId}"""));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal("FK_InterviewSlots_RecruitmentCampaigns_CampaignId", error.ConstraintName);
    }

    private async Task<InterviewSlot> SlotAsync(Action<InterviewSlot>? change = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var campaign = await db.RecruitmentCampaigns.AsNoTracking().OrderBy(c => c.CreatedAt).FirstAsync();
        var start = DateTime.UtcNow.Date.AddDays(3).AddHours(2);
        var slot = new InterviewSlot
        {
            Id = Guid.CreateVersion7(),
            CampaignId = campaign.Id,
            StartAt = start,
            EndAt = start.AddMinutes(30),
            Capacity = 3,
            Mode = SlotMode.InPerson,
            Location = "Phòng A101",
            CreatedBy = "manager@gmail.com",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        change?.Invoke(slot);
        return slot;
    }

    private async Task SaveAsync(InterviewSlot slot)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Add(slot);
        await db.SaveChangesAsync();
    }
}
