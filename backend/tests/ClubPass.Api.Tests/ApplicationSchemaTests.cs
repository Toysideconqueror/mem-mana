using ClubPass.Api.Features.Applications;
using ClubPass.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubPass.Api.Tests;

public sealed class ApplicationSchemaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task SameStudentId_TwiceInOneCampaign_IsRejectedByTheDatabase()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.Applications.Add(NewApplication("SE190001"));
        await db.SaveChangesAsync();
        db.Applications.Add(NewApplication("SE190001"));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    private static Application NewApplication(string studentId)
    {
        var now = DateTime.UtcNow;
        return new Application
        {
            Id = Guid.NewGuid(),
            CampaignId = DemoDataSeeder.OpenCampaignId,
            FullName = "Nguyễn Văn A",
            StudentId = studentId,
            Major = "Kỹ thuật phần mềm",
            Semester = "5",
            Email = "a@gmail.com",
            PhoneNumber = "0900000000",
            FacebookUrl = "https://facebook.com/a",
            ConsentVersion = "2026-12-v1",
            ConsentText = "I understand and accept the challenges and requirements of the CLB Truyền thông recruitment process.",
            ConsentedAt = now,
            SubmittedAt = now
        };
    }
}
