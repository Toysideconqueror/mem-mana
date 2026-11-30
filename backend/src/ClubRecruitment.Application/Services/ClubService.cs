using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Application.Interfaces.Services;

namespace ClubRecruitment.Application.Services;

public sealed class ClubService : IClubService
{
    public ClubService(IAppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
    }
}
