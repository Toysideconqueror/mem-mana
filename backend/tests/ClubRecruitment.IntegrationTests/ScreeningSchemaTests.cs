using ClubRecruitment.Application.DTOs.Screening;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Campaigns;
using ClubRecruitment.Domain.Entities.Screening;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ApplicationEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T10/T11 schema: RoundResult, RoundResultHistory and InterviewInvitation refuse impossible rows.</summary>
public sealed class ScreeningSchemaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Result_IsStoredWithUpperSnakeText_OnePerApplicationAndRound()
    {
        var applicationId = await CreateApplicationAsync();
        var screening = Result(applicationId, RoundType.Screening);
        await SaveAsync(screening);
        await SaveAsync(Result(applicationId, RoundType.Interview));

        var stored = await ScalarAsync(
            $"""SELECT "RoundType" || '/' || "Decision" AS "Value" FROM "RoundResults" WHERE "Id" = {screening.Id}""");
        var duplicate = await FailsAsync(Result(applicationId, RoundType.Screening));

        Assert.Equal("SCREENING/PENDING", stored);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicate.SqlState);
        Assert.Equal("IX_RoundResults_ApplicationId_RoundType", duplicate.ConstraintName);
    }

    public static TheoryData<string, Action<RoundResult>> InvalidResults => new()
    {
        { "CK_RoundResults_Publication", r => r.IsPublished = true },
        { "CK_RoundResults_Publication", r => { r.IsPublished = true; r.Decision = RoundDecision.Pass; r.PublishedAt = DateTime.UtcNow; } },
        { "CK_RoundResults_Publication", r => { r.IsPublished = true; r.PublishedAt = DateTime.UtcNow; r.PublishedBy = "m@gmail.com"; } },
        { "CK_RoundResults_Publication", r => r.PublishedBy = "m@gmail.com" },
        { "CK_RoundResults_Decided", r => r.DecidedBy = "m@gmail.com" },
        { "CK_RoundResults_Decided", r => r.DecidedAt = DateTime.UtcNow }
    };

    [Theory]
    [MemberData(nameof(InvalidResults))]
    public async Task InvalidResult_IsRejected(string constraint, Action<RoundResult> breakIt)
    {
        var result = Result(await CreateApplicationAsync(), RoundType.Screening);
        breakIt(result);

        var error = await FailsAsync(result);

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(constraint, error.ConstraintName);
    }

    [Fact]
    public async Task PublishedFinalDecision_IsStored()
    {
        await SaveAsync(Published(Result(await CreateApplicationAsync(), RoundType.Screening), RoundDecision.Fail));
    }

    [Theory]
    [InlineData("   ", RoundDecision.Pass, RoundDecision.Fail, "CK_RoundResultHistories_Reason")]
    [InlineData("", RoundDecision.Pass, RoundDecision.Fail, "CK_RoundResultHistories_Reason")]
    [InlineData("Phỏng vấn bổ sung", RoundDecision.Pass, RoundDecision.Pass, "CK_RoundResultHistories_Changed")]
    public async Task History_NeedsAReasonAndARealChange(string reason, RoundDecision from, RoundDecision to, string constraint)
    {
        var result = Published(Result(await CreateApplicationAsync(), RoundType.Interview), RoundDecision.Pass);
        await SaveAsync(result);

        var error = await FailsAsync(new RoundResultHistory
        {
            Id = Guid.CreateVersion7(),
            RoundResultId = result.Id,
            OldDecision = from,
            NewDecision = to,
            Reason = reason,
            ChangedBy = "manager@gmail.com",
            ChangedAt = DateTime.UtcNow
        });

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(constraint, error.ConstraintName);
    }

    [Fact]
    public async Task Invitation_OnePerApplication_StoredAsActive()
    {
        var result = Published(Result(await CreateApplicationAsync(), RoundType.Screening), RoundDecision.Pass);
        await SaveAsync(result);
        var invitation = Invitation(result);
        await SaveAsync(invitation);

        var stored = await ScalarAsync(
            $"""SELECT "Status" AS "Value" FROM "InterviewInvitations" WHERE "Id" = {invitation.Id}""");
        var duplicate = await FailsAsync(Invitation(result));

        Assert.Equal("ACTIVE", stored);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicate.SqlState);
        Assert.Equal("IX_InterviewInvitations_ApplicationId", duplicate.ConstraintName);
    }

    public static TheoryData<string, Action<InterviewInvitation>> InvalidInvitations => new()
    {
        { "CK_InterviewInvitations_DeadlineAfterCreated", i => i.BookingDeadline = i.CreatedAt },
        { "CK_InterviewInvitations_DeadlineAfterCreated", i => i.BookingDeadline = i.CreatedAt.AddHours(-1) },
        { "CK_InterviewInvitations_RevokeAudit", i => i.Status = InvitationStatus.Revoked },
        { "CK_InterviewInvitations_RevokeAudit", i => i.RevokedAt = DateTime.UtcNow },
        { "CK_InterviewInvitations_RevokeAudit", i => { i.Status = InvitationStatus.Revoked; i.RevokedBy = "m@gmail.com"; } }
    };

    [Theory]
    [MemberData(nameof(InvalidInvitations))]
    public async Task InvalidInvitation_IsRejected(string constraint, Action<InterviewInvitation> breakIt)
    {
        var result = Published(Result(await CreateApplicationAsync(), RoundType.Screening), RoundDecision.Pass);
        await SaveAsync(result);
        var invitation = Invitation(result);
        breakIt(invitation);

        var error = await FailsAsync(invitation);

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(constraint, error.ConstraintName);
    }

    [Fact]
    public async Task Application_WithResultHistory_CannotBeDeleted()
    {
        var applicationId = await CreateApplicationAsync();
        await SaveAsync(Result(applicationId, RoundType.Screening));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlAsync($"""DELETE FROM "Applications" WHERE "Id" = {applicationId}"""));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal("FK_RoundResults_Applications_ApplicationId", error.ConstraintName);
    }

    private static RoundResult Result(Guid applicationId, RoundType round) => new()
    {
        Id = Guid.CreateVersion7(),
        ApplicationId = applicationId,
        RoundType = round,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    private static RoundResult Published(RoundResult result, RoundDecision decision)
    {
        result.Decision = decision;
        result.DecidedBy = "manager@gmail.com";
        result.DecidedAt = DateTime.UtcNow;
        result.IsPublished = true;
        result.PublishedBy = "manager@gmail.com";
        result.PublishedAt = DateTime.UtcNow;
        return result;
    }

    private static InterviewInvitation Invitation(RoundResult result) => new()
    {
        Id = Guid.CreateVersion7(),
        ApplicationId = result.ApplicationId,
        RoundResultId = result.Id,
        BookingDeadline = DateTime.UtcNow.AddDays(3),
        CreatedBy = "manager@gmail.com",
        CreatedAt = DateTime.UtcNow
    };

    private async Task<Guid> CreateApplicationAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var campaignId = await db.RecruitmentCampaigns.Select(c => c.Id).FirstAsync();
        var application = new ApplicationEntity
        {
            Id = Guid.CreateVersion7(),
            CampaignId = campaignId,
            FullName = "Nguyễn Văn A",
            StudentId = $"SE{Random.Shared.Next(100000, 999999)}{Random.Shared.Next(1000)}",
            Major = "Kỹ thuật phần mềm",
            Semester = "5",
            Email = $"applicant.{Guid.NewGuid():N}@gmail.com",
            PhoneNumber = "0900000000",
            FacebookUrl = "https://facebook.com/a",
            ConsentVersion = "test",
            ConsentText = "test",
            ConsentedAt = DateTime.UtcNow,
            SubmittedAt = DateTime.UtcNow
        };
        db.Applications.Add(application);
        await db.SaveChangesAsync();
        return application.Id;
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

    private async Task<string> ScalarAsync(FormattableString sql)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.SqlQuery<string>(sql).SingleAsync();
    }
}
