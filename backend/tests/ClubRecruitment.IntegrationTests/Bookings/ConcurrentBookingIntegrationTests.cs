using System.Net;
using System.Net.Http.Json;
using ClubRecruitment.Application.Common.Utilities;
using ClubRecruitment.Application.DTOs.Bookings;
using ClubRecruitment.Domain.Entities.Applications;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Entities.Interviews;
using ClubRecruitment.Domain.Entities.Recruitment;
using ClubRecruitment.Domain.Enums;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ApplicantEntity = ClubRecruitment.Domain.Entities.Applications.Application;

namespace ClubRecruitment.IntegrationTests.Bookings;

public class ConcurrentBookingIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string TestConn = "Host=localhost;Port=5434;Database=club_recruitment_concurrency_test;Username=postgres;Password=postgres";
    private readonly WebApplicationFactory<Program> _factory;

    public ConcurrentBookingIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", TestConn);
        });
    }

    [Fact]
    public async Task ConcurrentBookingRequests_OnPostgresSlotWithCapacity2_NeverExceedsCapacity()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync();
        }

        Guid slotId;
        var tokens = new List<string>();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];

            var club = new Club { Id = Guid.NewGuid(), Name = $"Club {uniqueSuffix}", Slug = $"club-{uniqueSuffix}", IsActive = true };
            var staff = new AppUser
            {
                Id = Guid.NewGuid(),
                Email = $"staff-{uniqueSuffix}@edu.vn",
                NormalizedEmail = $"STAFF-{uniqueSuffix}@EDU.VN".ToUpperInvariant(),
                UserName = $"staff-{uniqueSuffix}@edu.vn",
                NormalizedUserName = $"STAFF-{uniqueSuffix}@EDU.VN".ToUpperInvariant(),
                FullName = "Staff",
                IsActive = true,
                SecurityStamp = Guid.NewGuid().ToString()
            };
            var campaign = new RecruitmentCampaign
            {
                Id = Guid.NewGuid(),
                ClubId = club.Id,
                Title = "Concurrency Campaign",
                OpenAtUtc = DateTime.UtcNow.AddDays(-5),
                CloseAtUtc = DateTime.UtcNow.AddDays(-1),
                Status = CampaignStatus.CLOSED,
                TermsVersion = "v1",
                CreatedByUserId = staff.Id
            };
            var round1 = new CampaignRound
            {
                Id = Guid.NewGuid(),
                CampaignId = campaign.Id,
                RoundType = CampaignRoundType.SCREENING,
                RoundOrder = 1,
                Title = "Screening"
            };
            var slot = new InterviewSlot
            {
                Id = Guid.NewGuid(),
                CampaignId = campaign.Id,
                StartAtUtc = DateTime.UtcNow.AddDays(3),
                EndAtUtc = DateTime.UtcNow.AddDays(3).AddHours(1),
                Mode = InterviewMode.ONLINE,
                LocationOrLink = "https://meet.google.com/concurrency",
                Capacity = 2,
                Status = InterviewSlotStatus.OPEN,
                CreatedByUserId = staff.Id
            };
            slotId = slot.Id;

            db.Clubs.Add(club);
            db.Users.Add(staff);
            db.RecruitmentCampaigns.Add(campaign);
            db.CampaignRounds.Add(round1);
            db.InterviewSlots.Add(slot);

            for (var i = 0; i < 8; i++)
            {
                var code = $"SE99{uniqueSuffix}{i}";
                var rawToken = ApplicationTokenHelper.GenerateRawToken();
                var app = new ApplicantEntity
                {
                    Id = Guid.NewGuid(),
                    CampaignId = campaign.Id,
                    FullName = $"Applicant {i}",
                    StudentCode = code,
                    NormalizedStudentCode = code.ToUpperInvariant(),
                    Major = "SE",
                    Semester = "K20",
                    Email = $"{code}@fpt.edu.vn",
                    NormalizedEmail = $"{code}@FPT.EDU.VN".ToUpperInvariant(),
                    PhoneNumber = "0900000000",
                    FacebookUrl = "https://facebook.com/app",
                    AcceptedTermsText = "Accepted",
                    TermsVersion = "v1",
                    AcceptedTermsAtUtc = DateTime.UtcNow,
                    SubmittedAtUtc = DateTime.UtcNow
                };

                db.Applications.Add(app);
                db.ApplicationAccessTokens.Add(new ApplicationAccessToken
                {
                    Id = Guid.NewGuid(),
                    ApplicationId = app.Id,
                    TokenHash = ApplicationTokenHelper.ComputeSha256Hex(rawToken),
                    ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
                });
                db.RoundResults.Add(new RoundResult
                {
                    Id = Guid.NewGuid(),
                    ApplicationId = app.Id,
                    CampaignRoundId = round1.Id,
                    Decision = RoundDecision.PASS,
                    DecidedByUserId = staff.Id,
                    DecidedAtUtc = DateTime.UtcNow,
                    IsPublished = true,
                    PublishedByUserId = staff.Id,
                    PublishedAtUtc = DateTime.UtcNow
                });
                db.InterviewInvitations.Add(new InterviewInvitation
                {
                    Id = Guid.NewGuid(),
                    ApplicationId = app.Id,
                    CampaignId = campaign.Id,
                    BookingDeadlineUtc = DateTime.UtcNow.AddDays(2),
                    Status = InvitationStatus.ACTIVE,
                    InvitedByUserId = staff.Id,
                    InvitedAtUtc = DateTime.UtcNow
                });

                tokens.Add(rawToken);
            }

            await db.SaveChangesAsync();
        }

        // Fire 8 concurrent HTTP POST /api/bookings requests simultaneously against Capacity = 2 slot!
        var tasks = tokens.Select(async token =>
        {
            using var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Application-Token", token);
            return await client.PostAsJsonAsync("/api/bookings", new CreateBookingRequest(slotId));
        });

        var responses = await Task.WhenAll(tasks);

        var createdCount = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        var conflictCount = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        Assert.Equal(2, createdCount);
        Assert.Equal(6, conflictCount);

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var activeBookings = await db.InterviewBookings
                .CountAsync(b => b.SlotId == slotId && b.Status == BookingStatus.ACTIVE);
            Assert.Equal(2, activeBookings);
        }
    }
}
