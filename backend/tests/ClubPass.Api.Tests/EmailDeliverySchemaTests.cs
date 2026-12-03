using ClubPass.Api.Features.EmailDeliveries;
using ClubPass.Api.Infrastructure.Email;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ClubPass.Api.Tests;

/// <summary>T19 schema: one row per business email (unique key); status and audit kept consistent.</summary>
public sealed class EmailDeliverySchemaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Delivery_IsStoredAsText_KeyIsUnique()
    {
        var first = Delivery();
        await SaveAsync(first);

        var stored = await ScalarAsync(
            $"""SELECT "Type" || '/' || "Status" AS "Value" FROM "EmailDeliveries" WHERE "Id" = {first.Id}""");
        var duplicate = await FailsAsync(Delivery(first.IdempotencyKey));

        Assert.Equal("APPLICATION_RECEIVED/SENDING", stored);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicate.SqlState);
        Assert.Equal("UX_EmailDeliveries_IdempotencyKey", duplicate.ConstraintName);
    }

    public static TheoryData<string, Action<EmailDelivery>> InvalidDeliveries => new()
    {
        { "CK_EmailDeliveries_AttemptCount", d => d.AttemptCount = 0 },
        { "CK_EmailDeliveries_SentAt", d => d.Status = EmailDeliveryStatus.Sent },
        { "CK_EmailDeliveries_SentAt", d => d.SentAt = DateTime.UtcNow },
        { "CK_EmailDeliveries_SentAt", d => { d.Status = EmailDeliveryStatus.Failed; d.SentAt = DateTime.UtcNow; } }
    };

    [Theory]
    [MemberData(nameof(InvalidDeliveries))]
    public async Task InvalidDelivery_IsRejected(string constraint, Action<EmailDelivery> breakIt)
    {
        var delivery = Delivery();
        breakIt(delivery);

        var error = await FailsAsync(delivery);

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(constraint, error.ConstraintName);
    }

    [Fact]
    public async Task SentDelivery_WithSentAt_IsValid_UnknownClubIsRejected()
    {
        var sent = Delivery();
        sent.Status = EmailDeliveryStatus.Sent;
        sent.SentAt = DateTime.UtcNow;
        await SaveAsync(sent);

        var orphan = Delivery();
        orphan.ClubId = Guid.NewGuid();
        var error = await FailsAsync(orphan);

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal("FK_EmailDeliveries_Clubs_ClubId", error.ConstraintName);
    }

    private static EmailDelivery Delivery(string? key = null) => new()
    {
        Id = Guid.CreateVersion7(),
        Type = EmailType.ApplicationReceived,
        IdempotencyKey = key ?? $"application:{Guid.NewGuid()}:received",
        ToEmail = "ung.vien@gmail.com",
        Subject = "Đã nhận hồ sơ",
        ProtectedBody = "ciphertext",
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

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
