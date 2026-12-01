using ClubRecruitment.Application.Common.Exceptions;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Clubs;
using ClubRecruitment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.UnitTests.Clubs;

public class ClubServiceTests
{
    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task GetPublicClubsAsync_ReturnsOnlyActiveClubsOrderedByName()
    {
        await using var db = CreateDbContext();
        db.Clubs.AddRange(
            new Club { Name = "Beta Club", Slug = "beta-club", ShortDescription = "Beta", IsActive = true },
            new Club { Name = "Alpha Club", Slug = "alpha-club", ShortDescription = "Alpha", IsActive = true },
            new Club { Name = "Hidden Club", Slug = "hidden-club", ShortDescription = "Hidden", IsActive = false });
        await db.SaveChangesAsync();

        var service = new ClubService(db);
        var result = await service.GetPublicClubsAsync();

        Assert.Equal(2, result.Count);
        Assert.Equal("Alpha Club", result[0].Name);
        Assert.Equal("Beta Club", result[1].Name);
    }

    [Fact]
    public async Task GetPublicClubByIdAsync_InactiveOrMissingClub_ThrowsNotFoundException()
    {
        await using var db = CreateDbContext();
        var inactive = new Club { Name = "Hidden Club", Slug = "hidden-club", IsActive = false };
        db.Clubs.Add(inactive);
        await db.SaveChangesAsync();

        var service = new ClubService(db);

        var ex1 = await Assert.ThrowsAsync<NotFoundException>(() => service.GetPublicClubByIdAsync(inactive.Id));
        Assert.Equal("CLUB_NOT_FOUND", ex1.ErrorCode);

        var ex2 = await Assert.ThrowsAsync<NotFoundException>(() => service.GetPublicClubByIdAsync(Guid.NewGuid()));
        Assert.Equal("CLUB_NOT_FOUND", ex2.ErrorCode);
    }
}
