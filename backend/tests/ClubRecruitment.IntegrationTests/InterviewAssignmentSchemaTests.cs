using ClubRecruitment.Domain.Entities.Assignments;
using ClubRecruitment.Domain.Entities.Slots;
using ClubRecruitment.Domain.Entities.StaffPermissions;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T13 schema: one active assignment per person and slot; no hard delete; audit kept consistent.</summary>
public sealed class InterviewAssignmentSchemaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Assignment_IsStoredActive_OnePerPersonAndSlot_ReassignAfterCancel()
    {
        var (slotId, permission) = await SlotAndInterviewerAsync();
        var first = Assignment(slotId, permission);
        await SaveAsync(first);

        var stored = await ScalarAsync(
            $"""SELECT "Status" AS "Value" FROM "InterviewAssignments" WHERE "Id" = {first.Id}""");
        var duplicate = await FailsAsync(Assignment(slotId, permission));
        Assert.Equal("ACTIVE", stored);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicate.SqlState);
        Assert.Equal("UX_InterviewAssignments_ActiveSlotInterviewer", duplicate.ConstraintName);

        await ExecuteAsync($"""
            UPDATE "InterviewAssignments" SET "Status" = 'CANCELLED', "CancelledAt" = now(), "CancelledBy" = 'm@gmail.com'
             WHERE "Id" = {first.Id}
            """);
        await SaveAsync(Assignment(slotId, permission));
    }

    public static TheoryData<string, Action<InterviewAssignment>> InvalidAssignments => new()
    {
        { "CK_InterviewAssignments_Email", a => a.InterviewerEmail = "Upper@gmail.com" },
        { "CK_InterviewAssignments_Email", a => a.InterviewerEmail = "no-at-sign" },
        { "CK_InterviewAssignments_Email", a => a.InterviewerEmail = "in side@gmail.com" },
        { "CK_InterviewAssignments_CancelAudit", a => a.Status = AssignmentStatus.Cancelled },
        { "CK_InterviewAssignments_CancelAudit", a => a.CancelledAt = DateTime.UtcNow },
        { "CK_InterviewAssignments_CancelAudit", a => { a.Status = AssignmentStatus.Cancelled; a.CancelledBy = "m@gmail.com"; } }
    };

    [Theory]
    [MemberData(nameof(InvalidAssignments))]
    public async Task InvalidAssignment_IsRejected(string constraint, Action<InterviewAssignment> breakIt)
    {
        var (slotId, permission) = await SlotAndInterviewerAsync();
        var assignment = Assignment(slotId, permission);
        breakIt(assignment);

        var error = await FailsAsync(assignment);

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(constraint, error.ConstraintName);
    }

    [Fact]
    public async Task SlotAndPermission_WithAssignments_CannotBeDeleted()
    {
        var (slotId, permission) = await SlotAndInterviewerAsync();
        await SaveAsync(Assignment(slotId, permission));

        var slot = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecuteAsync($"""DELETE FROM "InterviewSlots" WHERE "Id" = {slotId}"""));
        var grant = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecuteAsync($"""DELETE FROM "ClubUserPermissions" WHERE "Id" = {permission.Id}"""));

        Assert.Equal("FK_InterviewAssignments_InterviewSlots_SlotId", slot.ConstraintName);
        Assert.Equal("FK_InterviewAssignments_ClubUserPermissions_PermissionId", grant.ConstraintName);
    }

    private static InterviewAssignment Assignment(Guid slotId, ClubUserPermission permission) => new()
    {
        Id = Guid.CreateVersion7(),
        SlotId = slotId,
        PermissionId = permission.Id,
        InterviewerEmail = permission.Email,
        AssignedBy = "manager@gmail.com",
        AssignedAt = DateTime.UtcNow
    };

    private async Task<(Guid SlotId, ClubUserPermission Permission)> SlotAndInterviewerAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var campaign = await db.RecruitmentCampaigns.AsNoTracking().OrderBy(c => c.CreatedAt).FirstAsync();
        var start = DateTime.UtcNow.Date.AddDays(4).AddHours(Random.Shared.Next(0, 20));
        var slot = new InterviewSlot
        {
            Id = Guid.CreateVersion7(),
            CampaignId = campaign.Id,
            StartAt = start,
            EndAt = start.AddMinutes(30),
            Capacity = 2,
            Mode = SlotMode.InPerson,
            Location = "Phòng B202",
            CreatedBy = "manager@gmail.com",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var permission = new ClubUserPermission
        {
            Id = Guid.CreateVersion7(),
            ClubId = campaign.ClubId,
            Email = $"interviewer.{Guid.NewGuid():N}@gmail.com",
            Role = StaffRole.Interviewer,
            GrantedBy = "admin@clubpass.test",
            GrantedAt = DateTime.UtcNow
        };
        db.AddRange(slot, permission);
        await db.SaveChangesAsync();
        return (slot.Id, permission);
    }

    private async Task SaveAsync(object entity)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Add(entity);
        await db.SaveChangesAsync();
    }

    private async Task<PostgresException> FailsAsync(object entity)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(entity));
        return Assert.IsType<PostgresException>(error.InnerException);
    }

    private async Task ExecuteAsync(FormattableString sql)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(sql);
    }

    private async Task<string> ScalarAsync(FormattableString sql)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.SqlQuery<string>(sql).SingleAsync();
    }
}
